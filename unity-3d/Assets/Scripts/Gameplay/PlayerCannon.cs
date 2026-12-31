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
        public enum Weapon { Cannon, FireBlaster, LockOn, StraightLaser }

        /// Special blasters the player has unlocked from the SPACE BLASTER charge. The cannon is always there.
        // The Fire Blaster (the fireball) is available from the start: the features that used to unlock it are off in signed-in play.
        private static readonly HashSet<Weapon> _unlocked = new HashSet<Weapon> { Weapon.FireBlaster };
        public static bool IsUnlocked(Weapon w) => w == Weapon.Cannon || _unlocked.Contains(w);
        public static void Unlock(Weapon w) { if (w != Weapon.Cannon) _unlocked.Add(w); }

        [Header("Aiming")]
        [SerializeField] private Transform turretPivot;
        [SerializeField] private Transform firePoint;
        [SerializeField] private float rotationSpeed = 16f;
        [Tooltip("How forgiving a tap on a character is with a mouse (world units around the tap).")]
        [SerializeField] private float tapRadius = 0.9f;
        [Tooltip("Tap forgiveness on a phone or tablet. A finger is much bigger than a mouse pointer.")]
        [SerializeField] private float touchTapRadius = 1.6f;
        [Tooltip("A tap during the fire cooldown is kept this long and fires as soon as the blaster is ready.")]
        [SerializeField] private float shotBufferSeconds = 0.18f;

        [Header("Weapon")]
        [SerializeField] private Weapon weapon = Weapon.Cannon;
        [SerializeField] private float cannonRate = 6f;
        [Tooltip("Shots per second while the straight laser is held down.")]
        [SerializeField] private float laserRate = 16f;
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
        private float _bufferedShotUntil;   // a tap that arrived during cooldown waits here
        private bool _touchInput;           // the last tap came from a finger, not a mouse
        private float _noFundsBannerAt;     // stops the "not enough points" banner from spamming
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
        /// <summary>True when the latest shot came from a player tap (auto-fire does not count toward the SPACE BLASTER).</summary>
        public bool LastShotWasTap { get; private set; }
        /// <summary>GUN POWER on the dashboard (1-5): a bigger, brighter laser. It does not change the bet.</summary>
        public static int GunPower = 1;

        /// <summary>Kept for the HUD: true when not on the plain cannon.</summary>
        public bool AutoFire
        {
            get => weapon != Weapon.Cannon;
            set { if (!value) weapon = Weapon.Cannon; }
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

            // A bright plasma fireball + comet trail, so the shot is clearly visible (the thin laser bolt alone was easy to miss).
            var ball = new GameObject("Fireball");
            ball.transform.SetParent(_projectilePrefab.transform, false);
            ball.transform.localScale = Vector3.one * 0.5f;
            ball.AddComponent<MeshFilter>().sharedMesh = GalaxyFx.SphereMesh;
            var ballR = ball.AddComponent<MeshRenderer>();
            ballR.sharedMaterial = GalaxyFx.GlowMaterial(new Color(0.55f, 0.95f, 1f), 5.5f);
            ballR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var trail = _projectilePrefab.AddComponent<TrailRenderer>();
            trail.time = 0.16f;
            trail.startWidth = 0.34f; trail.endWidth = 0.02f;
            trail.numCapVertices = 4;
            trail.minVertexDistance = 0.05f;
            trail.sharedMaterial = GalaxyFx.LineMaterial(new Color(0.5f, 0.95f, 1f));
            trail.startColor = new Color(0.8f, 1f, 1f, 0.9f);
            trail.endColor = new Color(0.3f, 0.85f, 1f, 0f);
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            _projectilePrefab.transform.parent = transform;
        }

        private void Update()
        {
            _fireCooldown -= Time.deltaTime;
            if (_lockedTarget != null && _lockedTarget.IsDead) _lockedTarget = null;
            if (_lockedTarget != _bubbleShown) { _bubbleShown = _lockedTarget; LockBubble.Show(_lockedTarget); }   // bubble around the locked target

            if (!GameManager.InputBlocked)
            {
                HandlePress();
                HandleHold();
                HandleLockOn();

                // a quick tap that landed during cooldown fires as soon as the blaster is ready
                if (_bufferedShotUntil > Time.time && _fireCooldown <= 0f)
                {
                    _bufferedShotUntil = 0f;
                    TryFire(true);
                }
            }
            RotateTurret();
            UpdateRecoil();
        }

        // ---------------- Input ----------------

        private FishCreature _bubbleShown;
        private bool _welcomed;             // the announcer greets the player on the first shot (browsers allow no sound before a tap)
        private FishCreature _tapped;       // the character under the last tap: that shot is at this character

        private void HandlePress()
        {
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;

            _touchInput = pointer is Touchscreen;
            Vector2 screenPos = pointer.position.ReadValue();
            if (IsOverUI(screenPos)) return; // taps on buttons don't shoot
            if (!TryGetAimPoint(screenPos, out Vector3 point, out FishCreature tapped)) return;

            _aimPoint = point;
            _hasAim = true;
            _tapped = tapped;
            if (!_welcomed) { _welcomed = true; SoundManager.Instance?.Say("Welcome"); }
            SnapBarrel(point);

            // The gold target (owner's art) where they tapped.
            TapMarker.Show(point);
            MultiplayerTable.SendTap(screenPos);   // the other players at the table see your tap

            // Only the TARGET LOCK blaster locks on. Every other blaster just fires at the tap.
            if (weapon == Weapon.LockOn)
            {
                var prevLock = _lockedTarget;
                _lockedTarget = tapped;
                if (tapped != null && tapped != prevLock) WinBanner.Show("Target_Lock", 0.8f, 0.4f, 0.55f);  // small + see-through, not a full-screen pop-up
            }
            else _lockedTarget = null;

            // A won Laser Beam fires on the next tap, for free.
            if (SpecialAttacks.LaserArmed)
            {
                SpecialAttacks.FireLaser(MuzzlePosition, point - MuzzlePosition);
                _currentRecoil = recoilDistance * 2f;
                return;
            }

            TryFire(true);
        }

        private void HandleHold()
        {
            if (weapon != Weapon.StraightLaser) return;
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.isPressed || pointer.press.wasPressedThisFrame) return;
            _touchInput = pointer is Touchscreen;
            Vector2 screenPos = pointer.position.ReadValue();
            if (IsOverUI(screenPos)) return;
            if (TryGetAimPoint(screenPos, out Vector3 point, out FishCreature tapped))
            {
                _aimPoint = point;
                _hasAim = true;
                _tapped = tapped;
            }
            TryFire(false);
        }

        private void HandleLockOn()
        {
            if (weapon != Weapon.LockOn || _lockedTarget == null) return;
            _aimPoint = _lockedTarget.transform.position;
            TryFire(false);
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
            float radius = _touchInput ? touchTapRadius : tapRadius;
            var hits = Physics.SphereCastAll(ray, radius, 500f);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                var fish = h.collider.GetComponentInParent<FishCreature>();
                if (fish == null || fish.IsDead) continue;
                // A small character under the finger wins over a big one it is swimming across; among equals, the closest to the tap.
                float off = Vector3.Cross(ray.direction, fish.transform.position - ray.origin).magnitude;
                float score = off + (IsBig(fish) ? 1000f : 0f);
                if (score < best) { best = score; tapped = fish; }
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

        /// <summary>Most paid shots a second, whatever the weapon, so a player's money lasts. Signed-out play is not slowed.</summary>
        public const float PaidShotsPerSecond = 2f;

        private float CurrentRate()
        {
            // the fire blaster shoots twice as fast; the straight laser fires while held
            float rate = weapon == Weapon.StraightLaser ? laserRate : weapon == Weapon.FireBlaster ? cannonRate * 2f : weapon == Weapon.LockOn ? lockOnRate : cannonRate;
            rate *= BonusModes.FireRateBoost;
            return GameManager.ServerMode ? Mathf.Min(rate, PaidShotsPerSecond) : rate;
        }

        /// <param name="fromTap">true for a fresh tap: a tap during cooldown is kept briefly, not dropped.</param>
        private void TryFire(bool fromTap)
        {
            if (PurchasePanel.IsOpen || JackpotPopup.IsOpen) return;   // no shooting (or auto-fire) while adding money or on the jackpot page
            if (_fireCooldown > 0f)
            {
                if (fromTap) _bufferedShotUntil = Time.time + shotBufferSeconds;
                return;
            }
            bool free = BonusModes.FreePlay && !GameManager.ServerMode;   // no free shots while the server is paying
            if (GameManager.Instance != null && !GameManager.Instance.TrySpendBet())
            {
                // Say why nothing fired, so a tap never looks broken. The lockout has its own banner.
                if (!PayoutLimits.PlayerLockedOut && Time.time >= _noFundsBannerAt)
                {
                    _noFundsBannerAt = Time.time + 2f;
                    RaidBanner.Show("NOT ENOUGH POINTS. LOWER YOUR BET OR ADD POINTS.", new Color(1f, 0.6f, 0.2f), 2f);
                }
                if (!PayoutLimits.PlayerLockedOut) PurchasePanel.OutOfFunds();   // balance can't cover the bet: open the load pop-up
                return;
            }
            LastShotWasTap = fromTap;
            FireShot();

            if (!free && !GameManager.ServerMode)   // rockets and bonus games pay locally, so they are off in server play
            {
                int bet = GameManager.Instance != null ? GameManager.Instance.CurrentBet : 1;
                if (Random.value < GalaxyRaidRules.RocketChance) SpecialAttacks.Rockets(MuzzlePosition, bet);
                BonusModes.TryTrigger();
            }
        }

        // Each special weapon looks different: fire blaster = big orange fireball, target lock = magenta homing shot,
        // straight laser = long cyan beam. The cannon keeps the default look.
        private static void StyleShot(GameObject bullet, Weapon w)
        {
            Color tint; Vector3 scale;
            switch (w)
            {
                case Weapon.FireBlaster: tint = new Color(1f, 0.42f, 0.08f); scale = Vector3.one * 2.1f; break;
                case Weapon.LockOn:      tint = new Color(1f, 0.2f, 0.9f);   scale = Vector3.one * 1.3f; break;
                case Weapon.StraightLaser: tint = new Color(0.3f, 1f, 1f);   scale = new Vector3(0.35f, 0.35f, 3.2f); break;
                default: return;
            }
            bullet.transform.localScale = Vector3.Scale(bullet.transform.localScale, scale);
            var mpb = new MaterialPropertyBlock();
            foreach (var r in bullet.GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", tint);
                mpb.SetColor("_Color", tint);
                mpb.SetColor("_EmissionColor", tint * 2f);
                r.SetPropertyBlock(mpb);
            }
        }

        /// <summary>Turns a shot into the flying Inferno Meteor: the fireball art leads, with an orange trail.</summary>
        private static void DressAsFireball(GameObject bullet, float length)
        {
            var bolt = bullet.transform.Find("LaserBolt");
            if (bolt != null) bolt.gameObject.SetActive(false);
            var ball = bullet.transform.Find("Fireball");
            if (ball != null) ball.gameObject.SetActive(false);
            CasinoFx.AttachFireball(bullet, length);
            var trail = bullet.GetComponent<TrailRenderer>();
            if (trail == null) return;
            trail.time = 0.24f;
            trail.startWidth = 0.7f;
            trail.sharedMaterial = FireTrail;
            trail.startColor = new Color(1f, 0.7f, 0.25f, 0.9f);
            trail.endColor = new Color(1f, 0.2f, 0.05f, 0f);
        }

        private static Material _fireTrail;
        private static Material FireTrail
        {
            get { if (_fireTrail == null) _fireTrail = GalaxyFx.LineMaterial(new Color(1f, 0.5f, 0.12f)); return _fireTrail; }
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
            // The fireball (Inferno Meteor): the Fire Blaster, a Bomb, and every shot from the x2 / x3 side cannons.
            var skills = GameManager.Instance != null ? GameManager.Instance.Skills : null;
            bool bombArmed = skills != null && skills.Armed.HasValue && skills.Armed.Value == GalaxySkill.Bomb;
            bool fireball = weapon == Weapon.FireBlaster || bombArmed || GameManager.ShotMultiplier > 1;
            if (fireball) DressAsFireball(bullet, bombArmed ? 6f : GameManager.ShotMultiplier > 2 ? 5.2f : 4.2f);
            else StyleShot(bullet, weapon);
            // lightning beam from the barrel to the target, like the reference video
            ImpactFx.Lightning(spawnPos, _lockedTarget != null ? _lockedTarget.transform.position : target);
            MultiplierBlasters.FireAlong(_lockedTarget != null ? _lockedTarget.transform.position : target);

            // the multiplier blaster scales the shot: EffectiveBet already reflects x1/x2/x3 and was the amount spent
            int currentBet = GameManager.Instance != null ? GameManager.Instance.EffectiveBet : 1;
            var proj = bullet.GetComponent<PlasmaProjectile>();
            proj.Fire(fireDir, currentBet * damagePerBetRatio, currentBet, fireDir.magnitude, _lockedTarget != null ? _lockedTarget.transform : null);

            // The shot's outcome is decided now, before it lands. Aim only affects how it looks.
            proj.HasOutcome = true;
            proj.Fireball = fireball;
            if (GameManager.ServerMode)
            {
                // The server decides the shot. The net waits for its answer before it shows a catch.
                var ticket = new ShotTicket(currentBet);
                proj.Ticket = ticket;
                var boss = FishSpawner.ActiveLevelBoss;
                // An armed Laser or Bomb rides on this shot (server charges bet x targets). Off until ServerSkillsReady.
                string skill = null;
                var armed = GameManager.Instance != null ? GameManager.Instance.Skills.Armed : null;
                if (GalaxyRaidFeatures.FishingGrounds && GalaxyRaidFeatures.ServerSkillsReady && armed.HasValue)
                {
                    skill = armed.Value == GalaxySkill.Laser ? "laser" : "bomb";
                    GameManager.Instance.Skills.ConsumeArmed();
                }
                // The Bomb blast shows where it lands. Radius is in world units (the spec's 150 px is the on-screen size).
                if (skill == "bomb") GalaxyFx.FlashBall(target, 3f, new Color(1f, 0.55f, 0.15f));
                // Target-based catch: tell the server which character this shot is going to.
                var aimedFish = AimedCreature(target, boss);
                if (aimedFish != null) { ticket.Target = aimedFish; ticket.TargetId = aimedFish.Def.Id; }
                CashWorldServer.Instance.Shot(currentBet / 100.0, ticket.ShotId, boss != null ? boss.Id : null, skill, ticket.TargetId, res =>
                {
                    ticket.Apply(res);
                    GameManager.Instance?.OnServerResult(ticket);
                });
            }
            else
            {
                // Signed-out play (the sample scene): same rule as the server, the shot is rolled against the character it was aimed at.
                proj.LocalTarget = AimedCreature(target, FishSpawner.ActiveLevelBoss);
                if (proj.LocalTarget == null) proj.Prize = GalaxyRaidRules.RollShotPrize(currentBet, FishSpawner.ActiveLevelBoss);
            }

            var bolt = bullet.transform.Find("LaserBolt");
            if (bolt != null) bolt.GetComponent<FxSprite>()?.SetSizeScale(0.85f + 0.15f * GunPower);
            SoundManager.Instance?.PlayShoot((int)weapon, weapon == Weapon.FireBlaster ? 1.25f : 1f);
            SideBlasters.Instance?.Fire();
            Fired?.Invoke();
        }

        private static bool IsBig(FishCreature f)
        {
            return f.Def != null && (f.Def.IsBoss || f.Def.Tier == CharacterTier.Boss || f.Def.Tier == CharacterTier.Large);
        }

        private static bool Shootable(FishCreature f, CharacterDef activeBoss)
        {
            return f != null && !f.IsDead && f.Def != null
                && (!f.Def.IsLevelBoss || (activeBoss != null && activeBoss.Id == f.Def.Id));
        }

        /// <summary>
        /// The character a shot is going to: the locked target, or the live on-screen
        /// one nearest the aim point. A level boss counts only while it is the boss on screen. Null if nothing is on screen.
        /// </summary>
        private FishCreature AimedCreature(Vector3 aimPoint, CharacterDef activeBoss)
        {
            if (_lockedTarget != null && Shootable(_lockedTarget, activeBoss)) return _lockedTarget;
            if (Shootable(_tapped, activeBoss)) return _tapped;       // the player tapped this one: the shot is at it
            // The character nearest the aim point, wherever it is on screen, so every shot is at something that can fall.
            FishCreature best = null;
            float bestDist = float.MaxValue;
            foreach (var f in FishCreature.Active)
            {
                if (!Shootable(f, activeBoss) || !GalaxyFx.OnScreen(f.transform.position)) continue;
                float d = Mathf.Max(0f, Vector3.Distance(f.transform.position, aimPoint) - f.Radius);   // distance to its edge
                if (IsBig(f)) d += 1.5f;                              // a big body behind small ones must not soak up their shots
                if (d < bestDist) { bestDist = d; best = f; }
            }
            return best;
        }

        // ---------------- Weapons ----------------

        /// <summary>Moves to the next blaster: the cannon, then each unlocked special in turn.</summary>
        public void CycleWeapon()
        {
            var order = new List<Weapon> { Weapon.Cannon };
            foreach (var w in new[] { Weapon.FireBlaster, Weapon.LockOn, Weapon.StraightLaser }) if (IsUnlocked(w)) order.Add(w);
            int i = order.IndexOf(weapon);
            Select(order[(i + 1) % order.Count]);
            SoundManager.Instance?.PlayBetChange();
        }

        /// <summary>Equips a blaster, if it is unlocked, and shows its banner.</summary>
        public void Select(Weapon w)
        {
            if (!IsUnlocked(w)) return;
            if (w != weapon && w != Weapon.Cannon) SoundManager.Instance?.Say("Blaster_Upgraded");
            weapon = w;
            if (weapon != Weapon.LockOn) _lockedTarget = null;
            string banner = w == Weapon.Cannon ? "Cannon_Mode" : w == Weapon.FireBlaster ? "Multiplier" : w == Weapon.LockOn ? "Target_Lock" : "Boss_Bonus";
            WinBanner.Show(banner, 1.6f);
        }

        /// <summary>Older name used by the HUD's AUTO button.</summary>
        public void ToggleAutoFire() => CycleWeapon();

        /// <summary>Aim at a point and fire if the cannon is ready. Used by the demo autopilot.</summary>
        public void AutoShootAt(Vector3 point, FishCreature target)
        {
            _aimPoint = point; _hasAim = true; _lockedTarget = target;
            SnapBarrel(point);
            TryFire(false);
        }

        public static string WeaponLabel(Weapon w) => w == Weapon.Cannon ? "CANNON" : w == Weapon.FireBlaster ? "FIRE BLASTER" : w == Weapon.LockOn ? "TARGET LOCK" : "STRAIGHT LASER";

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
