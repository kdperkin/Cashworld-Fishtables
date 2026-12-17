using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using FishShooter.Audio;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// The player's cannon. Tap to shoot. Three weapons, like the cabinet's "switch weapon":
    ///   CANNON      - one shot per tap
    ///   MACHINE GUN - hold your finger down for rapid fire (faster shooting speed)
    ///   LOCK-ON     - tap a character to lock on; it keeps firing at that character until it is caught
    /// Each paid shot can also launch Rockets or start a bonus game.
    /// </summary>
    public class PlayerCannon : MonoBehaviour
    {
        public enum Weapon { Cannon, MachineGun, LockOn }

        [Header("Aiming")]
        [SerializeField] private Transform turretPivot;
        [SerializeField] private Transform firePoint;
        [SerializeField] private float rotationSpeed = 16f;
        [Tooltip("How forgiving a tap on a character is (world units around the tap).")]
        [SerializeField] private float tapRadius = 0.9f;

        [Header("Weapon")]
        [SerializeField] private Weapon weapon = Weapon.Cannon;
        [SerializeField] private float cannonRate = 6f;
        [SerializeField] private float machineGunRate = 10f;
        [SerializeField] private float lockOnRate = 5f;
        [SerializeField] private float damagePerBetRatio = 1.0f;

        [Header("Visual Feedback")]
        [SerializeField] private Transform barrelTransform;
        [SerializeField] private float recoilDistance = 0.35f;
        [SerializeField] private float recoilRecoverySpeed = 14f;

        private float _fireCooldown;
        private Vector3 _barrelInitialLocalPos;
        private float _currentRecoil;
        private Camera _mainCamera;
        private GameObject _projectilePrefab;

        private Vector3 _aimPoint;
        private bool _hasAim;
        private FishCreature _lockedTarget;
        private readonly List<RaycastResult> _uiHits = new List<RaycastResult>();

        public Weapon CurrentWeapon => weapon;
        /// <summary>Set by the CashWorld cannon skin: shots leave from the tip of its barrel.</summary>
        public Transform MuzzleOverride;
        public Vector3 MuzzlePosition => MuzzleOverride != null ? MuzzleOverride.position
            : firePoint != null ? firePoint.position : (turretPivot != null ? turretPivot.position : transform.position);
        /// <summary>Where the cannon is aiming (the tap, or the locked-on character), if it has aimed yet.</summary>
        public bool TryGetAim(out Vector3 aim)
        {
            aim = _lockedTarget != null && !_lockedTarget.IsDead ? _lockedTarget.transform.position : _aimPoint;
            return _hasAim;
        }
        /// <summary>Raised every time a shot leaves the cannon.</summary>
        public event System.Action Fired;
        /// <summary>GUN POWER on the dashboard (1-5): a bigger, brighter laser. It does not change the bet.</summary>
        public static int GunPower = 1;

        /// <summary>Kept for the HUD: true when not on the plain cannon.</summary>
        public bool AutoFire
        {
            get => weapon != Weapon.Cannon;
            set => weapon = value ? Weapon.MachineGun : Weapon.Cannon;
        }

        private void Awake()
        {
            _mainCamera = Camera.main;
            if (turretPivot == null) turretPivot = transform;
            if (barrelTransform != null) _barrelInitialLocalPos = barrelTransform.localPosition;
            CreateProjectilePrefab();
        }

        private void CreateProjectilePrefab()
        {
            _projectilePrefab = new GameObject("PlasmaBullet_Template");
            _projectilePrefab.SetActive(false);

            var filter = _projectilePrefab.AddComponent<MeshFilter>();
            var rend = _projectilePrefab.AddComponent<MeshRenderer>();
            var col = _projectilePrefab.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.5f;

            var body = _projectilePrefab.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            filter.sharedMesh = GalaxyFx.SphereMesh;
            rend.sharedMaterial = GalaxyFx.GlowMaterial(new Color(0.1f, 0.9f, 1.0f), 4.5f);
            rend.enabled = false;                       // the shot is drawn as the Azure Thunder laser bolt
            col.radius = 0.25f;

            _projectilePrefab.AddComponent<PlasmaProjectile>();
            _projectilePrefab.transform.localScale = Vector3.one;
            CasinoFx.AttachLaser(_projectilePrefab, 6f);
            _projectilePrefab.transform.parent = transform;
        }

        private void Update()
        {
            _fireCooldown -= Time.deltaTime;
            if (_lockedTarget != null && _lockedTarget.IsDead) _lockedTarget = null;

            if (!GameManager.InputBlocked)
            {
                HandlePress();
                HandleHold();
                HandleLockOn();
            }
            RotateTurret();
            UpdateRecoil();
        }

        // ---------------- Input ----------------

        private void HandlePress()
        {
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;

            Vector2 screenPos = pointer.position.ReadValue();
            if (IsOverUI(screenPos)) return; // taps on buttons don't shoot
            if (!TryGetAimPoint(screenPos, out Vector3 point, out FishCreature tapped)) return;

            _aimPoint = point;
            _hasAim = true;
            var prevLock = _lockedTarget;
            _lockedTarget = tapped;
            if (tapped != null && tapped != prevLock) WinBanner.Show("Target_Lock", 1.2f);
            SnapBarrel(point);

            // A won Laser Beam fires on the next tap, for free.
            if (SpecialAttacks.LaserArmed)
            {
                SpecialAttacks.FireLaser(MuzzlePosition, point - MuzzlePosition);
                _currentRecoil = recoilDistance * 2f;
                return;
            }

            TryFire();
        }

        private void HandleHold()
        {
            if (weapon != Weapon.MachineGun) return;
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.isPressed || pointer.press.wasPressedThisFrame) return;
            Vector2 screenPos = pointer.position.ReadValue();
            if (IsOverUI(screenPos)) return;
            if (TryGetAimPoint(screenPos, out Vector3 point, out FishCreature tapped))
            {
                _aimPoint = point;
                _hasAim = true;
                _lockedTarget = tapped;
            }
            TryFire();
        }

        private void HandleLockOn()
        {
            if (weapon != Weapon.LockOn || _lockedTarget == null) return;
            _aimPoint = _lockedTarget.transform.position;
            TryFire();
        }

        private bool IsOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            var data = new PointerEventData(es) { position = screenPos };
            _uiHits.Clear();
            es.RaycastAll(data, _uiHits);
            return _uiHits.Count > 0;
        }

        private bool TryGetAimPoint(Vector2 screenPos, out Vector3 point, out FishCreature tapped)
        {
            point = Vector3.zero;
            tapped = null;
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null) return false;

            Ray ray = _mainCamera.ScreenPointToRay(screenPos);
            var hits = Physics.SphereCastAll(ray, tapRadius, 500f);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                var fish = h.collider.GetComponentInParent<FishCreature>();
                if (fish == null || fish.IsDead) continue;
                if (h.distance < best) { best = h.distance; tapped = fish; }
            }

            if (tapped != null)
            {
                point = tapped.transform.position;
                return true;
            }

            Plane lane = new Plane(-_mainCamera.transform.forward, Vector3.zero);
            if (!lane.Raycast(ray, out float enter)) return false;
            point = ray.GetPoint(enter);
            return true;
        }

        // ---------------- Firing ----------------

        private float CurrentRate()
        {
            float rate = weapon == Weapon.MachineGun ? machineGunRate : weapon == Weapon.LockOn ? lockOnRate : cannonRate;
            return rate * BonusModes.FireRateBoost;
        }

        private void TryFire()
        {
            if (_fireCooldown > 0f) return;
            bool free = BonusModes.FreePlay && !GameManager.ServerMode;   // no free shots while the server is paying
            if (GameManager.Instance != null && !GameManager.Instance.TrySpendBet()) return;
            FireShot();

            if (!free && !GameManager.ServerMode)   // rockets and bonus games pay locally, so they are off in server play
            {
                int bet = GameManager.Instance != null ? GameManager.Instance.CurrentBet : 1;
                if (Random.value < GalaxyRaidRules.RocketChance) SpecialAttacks.Rockets(MuzzlePosition, bet);
                BonusModes.TryTrigger();
            }
        }

        public void FireShot()
        {
            _fireCooldown = 1f / Mathf.Max(0.1f, CurrentRate());
            _currentRecoil = recoilDistance;

            Vector3 spawnPos = MuzzlePosition + (firePoint == null && MuzzleOverride == null ? turretPivot.forward * 2.5f : Vector3.zero);
            Vector3 target = _hasAim ? _aimPoint : spawnPos + turretPivot.forward * 20f;
            Vector3 fireDir = target - spawnPos;
            if (fireDir.sqrMagnitude < 0.001f) fireDir = turretPivot.forward;

            GameObject bullet = Instantiate(_projectilePrefab, spawnPos, Quaternion.LookRotation(fireDir.normalized));
            bullet.transform.parent = null;
            bullet.SetActive(true);

            int currentBet = GameManager.Instance != null ? GameManager.Instance.CurrentBet : 1;
            var proj = bullet.GetComponent<PlasmaProjectile>();
            proj.Fire(fireDir, currentBet * damagePerBetRatio, currentBet, fireDir.magnitude, _lockedTarget != null ? _lockedTarget.transform : null);

            // The shot's outcome is decided now, before it lands. Aim only affects how it looks.
            proj.HasOutcome = true;
            if (GameManager.ServerMode)
            {
                // The server decides the shot. The net waits for its answer before it shows a catch.
                var ticket = new ShotTicket(currentBet);
                proj.Ticket = ticket;
                var boss = FishSpawner.ActiveLevelBoss;
                CashWorldServer.Instance.Shot(currentBet / 100, ticket.ShotId, boss != null ? boss.Id : null, res =>
                {
                    ticket.Apply(res);
                    GameManager.Instance?.OnServerResult(ticket);
                });
            }
            else proj.Prize = GalaxyRaidRules.RollShotPrize(currentBet, FishSpawner.ActiveLevelBoss);

            var bolt = bullet.transform.Find("LaserBolt");
            if (bolt != null) bolt.GetComponent<FxSprite>()?.SetSizeScale(0.85f + 0.15f * GunPower);
            SoundManager.Instance?.PlayShoot((int)weapon, weapon == Weapon.MachineGun ? 1.25f : 1f);
            SideBlasters.Instance?.Fire();
            Fired?.Invoke();
        }

        // ---------------- Weapons ----------------

        public void CycleWeapon()
        {
            weapon = weapon == Weapon.Cannon ? Weapon.MachineGun : weapon == Weapon.MachineGun ? Weapon.LockOn : Weapon.Cannon;
            if (weapon != Weapon.LockOn) _lockedTarget = null;
            SoundManager.Instance?.PlayBetChange();
            if (weapon == Weapon.Cannon) WinBanner.Show("Cannon_Mode", 1.6f);
            else if (weapon == Weapon.LockOn) WinBanner.Show("Lock_and_Load", 1.6f);
        }

        /// <summary>Older name used by the HUD's AUTO button.</summary>
        public void ToggleAutoFire() => CycleWeapon();

        /// <summary>Aim at a point and fire if the cannon is ready. Used by the demo autopilot.</summary>
        public void AutoShootAt(Vector3 point, FishCreature target)
        {
            _aimPoint = point; _hasAim = true; _lockedTarget = target;
            SnapBarrel(point);
            TryFire();
        }

        public static string WeaponLabel(Weapon w) => w == Weapon.Cannon ? "CANNON" : w == Weapon.MachineGun ? "MACHINE GUN" : "LOCK-ON";

        // ---------------- Visuals ----------------

        private void SnapBarrel(Vector3 point)
        {
            Vector3 dir = point - turretPivot.position;
            if (dir.sqrMagnitude > 0.001f) turretPivot.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        private void RotateTurret()
        {
            if (!_hasAim) return;
            Vector3 aim = _lockedTarget != null ? _lockedTarget.transform.position : _aimPoint;
            Vector3 dir = aim - turretPivot.position;
            if (dir.sqrMagnitude < 0.001f) return;
            Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);
            turretPivot.rotation = Quaternion.Slerp(turretPivot.rotation, look, Time.deltaTime * rotationSpeed);
        }

        private void UpdateRecoil()
        {
            if (barrelTransform == null) return;
            _currentRecoil = Mathf.MoveTowards(_currentRecoil, 0f, Time.deltaTime * recoilRecoverySpeed);
            barrelTransform.localPosition = _barrelInitialLocalPos - Vector3.forward * _currentRecoil;
        }
    }
}
