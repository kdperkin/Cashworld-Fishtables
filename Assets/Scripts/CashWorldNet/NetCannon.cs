using UnityEngine;

// ============================================================
//  CashWorld — NetCannon.cs
//  Example 3D cannon for a top-down or angled table camera.
//  Aims where the mouse/finger points on the table plane and
//  fires NetBullet prefabs. Replace the visuals freely; keep the
//  TryReserveShot → Launch sequence.
//
//  Keys (for testing): 1–5 weapon, Q/E multiplier.
// ============================================================

namespace CashWorld.Net
{
    public class NetCannon : MonoBehaviour
    {
        public NetBullet bulletPrefab;
        public Transform muzzle;               // where bullets spawn; barrel should face +Z
        public Transform barrel;               // rotates to aim
        [Tooltip("Height of the playfield the fish swim on (world Y)")]
        public float tableHeight = 0f;
        public float fireInterval = 0.25f;

        float lastShot = -1f;

        void Update()
        {
            var session = FishTableSession.Current;
            var cam = Camera.main;
            if (session == null || cam == null) return;

            // Aim at the point under the pointer on the table plane
            Vector3 screen = Input.touchCount > 0 ? (Vector3)Input.GetTouch(0).position : Input.mousePosition;
            Ray ray = cam.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, new Vector3(0, tableHeight, 0));
            if (plane.Raycast(ray, out float dist))
            {
                Vector3 target = ray.GetPoint(dist);
                Vector3 flat = target - barrel.position; flat.y = 0;
                if (flat.sqrMagnitude > 0.01f) barrel.rotation = Quaternion.LookRotation(flat);
            }

            // Bet selection shortcuts
            for (int i = 0; i < 5; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) session.SetWeapon(i);
            if (Input.GetKeyDown(KeyCode.E)) StepMultiplier(session, +1);
            if (Input.GetKeyDown(KeyCode.Q)) StepMultiplier(session, -1);

            bool firing = Input.touchCount > 0 || Input.GetMouseButton(0);
            if (firing && Time.time - lastShot >= fireInterval && session.TryReserveShot())
            {
                lastShot = Time.time;
                var b = Instantiate(bulletPrefab, muzzle.position, muzzle.rotation);
                b.Launch(muzzle.forward, session.WeaponIndex, session.Multiplier);
            }
        }

        static void StepMultiplier(FishTableSession s, int dir)
        {
            if (s.Table?.multipliers == null) return;
            int idx = System.Array.IndexOf(s.Table.multipliers, s.Multiplier);
            int next = Mathf.Clamp(idx + dir, 0, s.Table.multipliers.Length - 1);
            s.SetMultiplier(s.Table.multipliers[next]);
        }
    }
}
