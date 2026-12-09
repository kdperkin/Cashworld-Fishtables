using UnityEngine;

// ============================================================
//  CashWorld — NetBullet.cs
//  A 3D bullet. Put it on your bullet prefab together with a
//  trigger Collider (e.g. SphereCollider, Is Trigger on) and a
//  kinematic Rigidbody. The cannon sets weapon and multiplier
//  when it fires; the bullet reports the FIRST fish it touches
//  and disappears. A bullet that hits nothing costs nothing.
//
//  Optional: give your table walls the tag "TableWall" and the
//  bullet will bounce off them like a classic fish table.
// ============================================================

namespace CashWorld.Net
{
    [RequireComponent(typeof(Collider))]
    public class NetBullet : MonoBehaviour
    {
        [HideInInspector] public int weapon;
        [HideInInspector] public int multiplier;

        public float speed = 18f;
        public float lifetime = 4f;
        public int maxBounces = 3;

        Vector3 direction;
        int bounces;
        bool spent;

        public void Launch(Vector3 dir, int weaponIndex, int mult)
        {
            direction = dir.normalized;
            weapon = weaponIndex;
            multiplier = mult;
            transform.rotation = Quaternion.LookRotation(direction);
            Destroy(gameObject, lifetime);
        }

        void Update() => transform.position += direction * speed * Time.deltaTime;

        void OnTriggerEnter(Collider other)
        {
            if (spent) return;

            if (other.CompareTag("TableWall") && bounces < maxBounces)
            {
                // Reflect off the wall's surface
                Vector3 normal = (transform.position - other.ClosestPoint(transform.position)).normalized;
                if (normal.sqrMagnitude < 0.01f) normal = -direction;
                direction = Vector3.Reflect(direction, normal).normalized;
                transform.rotation = Quaternion.LookRotation(direction);
                bounces++;
                return;
            }

            var fish = other.GetComponentInParent<NetFish>();
            if (fish == null || fish.IsCaptured) return;
            spent = true;
            fish.OnBulletHit(this);
            Destroy(gameObject);
        }
    }
}
