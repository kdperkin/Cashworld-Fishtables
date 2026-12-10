using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using FishShooter.Audio;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Tap-to-shoot cannon. Every tap (finger or mouse click) turns the cannon toward the
    /// tapped spot and fires one plasma net. Tapping directly on a character locks the shot
    /// onto that character so it follows it while it swims.
    /// </summary>
    public class PlayerCannon : MonoBehaviour
    {
        [Header("Aiming")]
        [SerializeField] private Transform turretPivot;
        [SerializeField] private Transform firePoint;
        [SerializeField] private float rotationSpeed = 16f;
        [Tooltip("How forgiving a tap on a character is (world units around the tap).")]
        [SerializeField] private float tapRadius = 0.9f;

        [Header("Weapon")]
        [Tooltip("Fastest a player can tap-fire (shots per second).")]
        [SerializeField] private float fireRate = 6.0f;
        [SerializeField] private float damagePerBetRatio = 1.0f;
        [SerializeField] private bool autoFire = false;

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

        public bool AutoFire
        {
            get => autoFire;
            set => autoFire = value;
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

            // Kinematic body so trigger hits register against the characters' colliders.
            var body = _projectilePrefab.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            filter.sharedMesh = sphere.GetComponent<MeshFilter>().sharedMesh;
            Destroy(sphere);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(urpLit);
            mat.SetColor("_BaseColor", new Color(0.1f, 0.9f, 1.0f));
            mat.SetColor("_EmissionColor", new Color(0.2f, 1.4f, 2.5f) * 4.5f);
            mat.EnableKeyword("_EMISSION");
            rend.sharedMaterial = mat;

            _projectilePrefab.AddComponent<PlasmaProjectile>();
            _projectilePrefab.transform.localScale = new Vector3(0.45f, 0.45f, 0.8f);
            _projectilePrefab.transform.parent = transform;
        }

        private void Update()
        {
            _fireCooldown -= Time.deltaTime;
            if (_lockedTarget != null && _lockedTarget.IsDead) _lockedTarget = null;

            HandleTap();
            HandleAutoFire();
            RotateTurret();
            UpdateRecoil();
        }

        // ---------------- Input ----------------

        private void HandleTap()
        {
            // Pointer covers touch screens, mouse and pen, so the same code works on phone and desktop.
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;

            Vector2 screenPos = pointer.position.ReadValue();
            if (IsOverUI(screenPos)) return; // taps on buttons don't shoot

            if (!TryGetAimPoint(screenPos, out Vector3 point, out FishCreature tapped)) return;

            _aimPoint = point;
            _hasAim = true;
            _lockedTarget = tapped;

            // Snap the barrel to the tap so the shot leaves in the right direction immediately.
            Vector3 dir = point - turretPivot.position;
            if (dir.sqrMagnitude > 0.001f) turretPivot.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            TryFire();
        }

        private void HandleAutoFire()
        {
            if (!autoFire || !_hasAim) return;
            if (_lockedTarget != null) _aimPoint = _lockedTarget.transform.position;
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

            // A thick ray makes small, fast characters easy to tap.
            var hits = Physics.SphereCastAll(ray, tapRadius, 500f);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                var fish = h.collider.GetComponentInParent<FishCreature>();
                if (fish == null || fish.IsDead) continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    tapped = fish;
                }
            }

            if (tapped != null)
            {
                point = tapped.transform.position;
                return true;
            }

            // Empty space: aim at the swim lane (the plane the characters move through).
            Plane lane = new Plane(-_mainCamera.transform.forward, new Vector3(0f, 0f, transform.position.z));
            if (!lane.Raycast(ray, out float enter)) return false;
            point = ray.GetPoint(enter);
            return true;
        }

        // ---------------- Firing ----------------

        private void TryFire()
        {
            if (_fireCooldown > 0f) return;
            if (GameManager.Instance != null && !GameManager.Instance.TrySpendBet()) return;
            FireShot();
        }

        public void FireShot()
        {
            _fireCooldown = 1f / Mathf.Max(0.1f, fireRate);
            _currentRecoil = recoilDistance;

            Vector3 spawnPos = firePoint != null ? firePoint.position : turretPivot.position + turretPivot.forward * 2.5f;
            Vector3 target = _hasAim ? _aimPoint : spawnPos + turretPivot.forward * 20f;
            Vector3 fireDir = (target - spawnPos);
            if (fireDir.sqrMagnitude < 0.001f) fireDir = turretPivot.forward;

            GameObject bullet = Instantiate(_projectilePrefab, spawnPos, Quaternion.LookRotation(fireDir.normalized));
            bullet.transform.parent = null;
            bullet.SetActive(true);

            int currentBet = GameManager.Instance != null ? GameManager.Instance.CurrentBet : 20;
            float damage = currentBet * damagePerBetRatio;

            var proj = bullet.GetComponent<PlasmaProjectile>();
            proj.Fire(fireDir, damage, currentBet, fireDir.magnitude, _lockedTarget != null ? _lockedTarget.transform : null);

            SoundManager.Instance?.PlayShoot();
        }

        // ---------------- Visuals ----------------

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

        public void ToggleAutoFire()
        {
            autoFire = !autoFire;
        }
    }
}
