using FishShooter.UI;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// The CashWorld Space Blaster: the cannon from the dashboard design, standing on the console's pedestal.
    /// The body (CASHWORLD SPACE BLASTER plate) stays put; the tower barrel turns toward every tap (or the locked
    /// character) and shots leave from its tip, flying the same way it points. Sized and placed from the dashboard
    /// so it lines up with the console art on any screen.
    /// </summary>
    public class CannonSkin : MonoBehaviour
    {
        // design pixels: barrel pivot, barrel tip (muzzle) and the sprites' sizes
        const float PivotX = 835f, PivotY = 590f, TipY = 405f;
        [Tooltip("Plane distance in front of the play lane (keeps the cannon in front of the characters).")]
        public float depth = -3f;
        [Tooltip("Turn limit either side of straight up, degrees.")]
        public float maxAngle = 82f;
        public float turnSpeed = 18f;
        public float recoil = 9f;     // design pixels

        // Straight Laser: the Azure Thunder Cannon 3D model replaces the barrel while that weapon is selected.
        // Loaded from Resources, so it needs no scene setup. Tune the scale and turn here if it looks off.
        const string LaserModelPath = "Weapons/AzureThunderCannon/AzureThunderCannon";   // light prefab (MeshSlimmer); the heavy FBX lives outside Resources
        const float LaserModelScale = 1f;
        static readonly Vector3 LaserModelTurn = new Vector3(0f, 0f, 0f);

        private PlayerCannon _cannon;
        private Transform _barrel, _body, _muzzle, _laserModel;
        private float _angle, _recoil;
        private Camera _cam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Resources.Load<Sprite>("HUD/Cannon_Barrel") == null) return;
            var c = FindAnyObjectByType<PlayerCannon>();
            if (c != null && c.GetComponent<CannonSkin>() == null) c.gameObject.AddComponent<CannonSkin>();
        }

        private void Start()
        {
            _cannon = GetComponent<PlayerCannon>();
            _cam = Camera.main;
            // hide the old 3D turret
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.GetComponentInParent<PlasmaProjectile>(true) == null) r.enabled = false;   // keep the shot template's laser

            var root = new GameObject("SpaceBlaster").transform;          // not a child: the old turret moves/rotates
            _body = Piece("Body", "HUD/Cannon_Body", root, 10);
            _barrel = Piece("Barrel", "HUD/Cannon_Barrel", root, 9);        // behind the body
            _muzzle = new GameObject("Muzzle").transform;
            _muzzle.SetParent(_barrel, false);
            _muzzle.localPosition = new Vector3(0f, (PivotY - TipY) / 100f, 0f);   // sprites are 100 px per unit
            _cannon.MuzzleOverride = _muzzle;
            var model = Resources.Load<GameObject>(LaserModelPath);
            if (model != null)
            {
                _laserModel = Instantiate(model, root).transform;
                _laserModel.gameObject.SetActive(false);
            }
            _cannon.Fired += () => _recoil = recoil;
        }

        private static Transform Piece(string name, string sprite, Transform parent, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Resources.Load<Sprite>(sprite);
            sr.sortingOrder = order;
            return go.transform;
        }

        private void LateUpdate()
        {
            if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
            // where the pivot sits on screen: the dashboard is laid out in 1672 x 941 design pixels, fitted to the screen
            float s = CashWorldDashboard.FitScale;
            Vector2 pivotScreen = new Vector2(Screen.width * 0.5f + (PivotX - CashWorldDashboard.RefW * 0.5f) * s, (CashWorldDashboard.RefH - PivotY) * s);
            Vector3 pivotWorld = ScreenToPlane(pivotScreen, depth);
            float dist = Vector3.Distance(_cam.transform.position, pivotWorld);
            float worldPerPixel = 2f * dist * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            float scale = worldPerPixel * s * 100f;                          // 100 px per unit in the sprites

            // turn toward the aim, in screen space so the barrel points exactly at the tap
            float target = _angle;
            if (_cannon.TryGetAim(out Vector3 aim))
            {
                Vector3 a = _cam.WorldToScreenPoint(aim);
                Vector2 d = new Vector2(a.x, a.y) - pivotScreen;
                if (d.sqrMagnitude > 4f) target = Mathf.Clamp(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, -maxAngle, maxAngle);
            }
            _angle = Mathf.LerpAngle(_angle, target, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
            _recoil = Mathf.MoveTowards(_recoil, 0f, Time.deltaTime * 60f);

            Quaternion face = _cam.transform.rotation;
            _body.position = pivotWorld;
            _body.rotation = face;
            _body.localScale = Vector3.one * scale;
            Quaternion turn = face * Quaternion.Euler(0f, 0f, -_angle);
            _barrel.rotation = turn;
            _barrel.localScale = Vector3.one * scale;
            _barrel.position = pivotWorld - (turn * Vector3.up) * (_recoil / 100f * scale);

            // Straight Laser: show the 3D cannon in place of the barrel sprite
            bool laser = _laserModel != null && _cannon.CurrentWeapon == PlayerCannon.Weapon.StraightLaser;
            _barrel.gameObject.SetActive(!laser);
            if (laser)
            {
                _laserModel.gameObject.SetActive(true);
                _laserModel.position = _barrel.position;
                _laserModel.rotation = turn * Quaternion.Euler(LaserModelTurn);
                _laserModel.localScale = Vector3.one * (scale * LaserModelScale);
            }
            else if (_laserModel != null) _laserModel.gameObject.SetActive(false);
        }

        private Vector3 ScreenToPlane(Vector2 screen, float z)
        {
            Ray r = _cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            var plane = new Plane(Vector3.forward, new Vector3(0f, 0f, z));
            return plane.Raycast(r, out float t) ? r.GetPoint(t) : r.GetPoint(20f);
        }
    }
}
