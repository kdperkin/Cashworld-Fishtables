using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Plasma shot. Flies to the tapped spot and bursts into a net there.
    /// If the player tapped a character, the shot follows that character until it hits.
    /// </summary>
    public class PlasmaProjectile : MonoBehaviour
    {
        [Header("Projectile Stats")]
        [SerializeField] private float speed = 38f;
        [SerializeField] private float lifetime = 2.5f;
        [SerializeField] private float netRadius = 2.5f;
        [SerializeField] private float homingTurnRate = 14f;

        private Vector3 _direction;
        private float _damage = 25f;
        private int _betValue = 20;
        private float _timer;
        private float _maxDistance = 999f;
        private float _travelled;
        private Transform _target;
        private bool _hasCollided;

        /// <summary>True for a paid shot whose outcome was decided when it was fired. Prize = the character it wins (null = nothing).</summary>
        public bool HasOutcome;
        public CharacterDef Prize;
        /// <summary>Set for a shot the server decides (signed-in play). Overrides Prize.</summary>
        public ShotTicket Ticket;
        /// <summary>Signed-out play: the character this shot is rolled against when it lands.</summary>
        public FishCreature LocalTarget;
        /// <summary>This shot is a fireball: it bursts in flame where it lands.</summary>
        public bool Fireball;

        public void Fire(Vector3 direction, float damage, int betValue, float maxDistance = 999f, Transform target = null)
        {
            _direction = direction.normalized;
            _damage = damage;
            _betValue = betValue;
            _maxDistance = Mathf.Max(1f, maxDistance);
            _target = target;
            transform.rotation = Quaternion.LookRotation(_direction);
        }

        private void Update()
        {
            if (_hasCollided) return;

            float step = speed * Time.deltaTime;
            _timer += Time.deltaTime;

            if (_target != null)
            {
                var fish = _target.GetComponent<FishCreature>();
                if (fish == null || fish.IsDead)
                {
                    _target = null;
                }
                else
                {
                    Vector3 toTarget = _target.position - transform.position;
                    // Reached it this frame (works even at low frame rates where one step is large).
                    if (toTarget.magnitude <= step + 0.8f)
                    {
                        transform.position = _target.position;
                        ExplodeNet(transform.position);
                        return;
                    }
                    _direction = Vector3.Slerp(_direction, toTarget.normalized, Mathf.Clamp01(Time.deltaTime * homingTurnRate)).normalized;
                    transform.rotation = Quaternion.LookRotation(_direction);
                }
            }

            // Untargeted shots burst exactly where the player tapped.
            if (_target == null && _travelled + step >= _maxDistance)
            {
                transform.position += _direction * (_maxDistance - _travelled);
                ExplodeNet(transform.position);
                return;
            }

            transform.position += _direction * step;
            _travelled += step;

            if (_timer >= lifetime)
            {
                ExplodeNet(transform.position);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_hasCollided) return;
            var fish = other.GetComponentInParent<FishCreature>();
            if (fish != null && !fish.IsDead)
            {
                ExplodeNet(transform.position);
            }
        }

        private void ExplodeNet(Vector3 position)
        {
            _hasCollided = true;
            if (Fireball)
            {
                GalaxyFx.FlashBall(position, 1.7f, new Color(1f, 0.5f, 0.12f), 0.28f, 5f);
                GalaxyFx.Flash(position, 2.4f, new Color(1f, 0.32f, 0.08f), 0.32f, 4f);
            }
            if (Ticket != null) NetExplosion.SpawnForServerShot(position, netRadius, _betValue, Ticket);
            else if (LocalTarget != null && !LocalTarget.IsDead) LocalTarget.OnNetHit(_betValue, 1);
            else if (HasOutcome) NetExplosion.SpawnForShot(position, netRadius, _betValue, Prize);
            else NetExplosion.Spawn(position, netRadius, _damage, _betValue);
            Destroy(gameObject);
        }
    }
}
