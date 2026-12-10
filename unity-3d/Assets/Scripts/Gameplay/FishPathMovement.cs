using UnityEngine;

namespace FishShooter.Gameplay
{
    public class FishPathMovement : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float speed = 3.5f;
        [SerializeField] private float turnSpeed = 4.5f;
        [SerializeField] private float wobbleFrequency = 4.0f;
        [SerializeField] private float wobbleAmplitude = 0.35f;

        private Vector3[] _waypoints;
        private int _currentWaypointIndex = 0;
        private float _timeOffset;
        private bool _initialized = false;

        public void InitializePath(Vector3[] waypoints, float moveSpeed, float turnSpd = 4.5f)
        {
            _waypoints = waypoints;
            _currentWaypointIndex = 0;
            speed = moveSpeed;
            turnSpeed = turnSpd;
            _timeOffset = Random.Range(0f, 100f);
            _initialized = true;

            if (waypoints != null && waypoints.Length > 0)
            {
                transform.position = waypoints[0];
            }
        }

        private void Update()
        {
            if (!_initialized || _waypoints == null || _waypoints.Length == 0) return;

            Vector3 targetPoint = _waypoints[_currentWaypointIndex];
            Vector3 toTarget = targetPoint - transform.position;

            if (toTarget.sqrMagnitude < 0.8f)
            {
                _currentWaypointIndex++;
                if (_currentWaypointIndex >= _waypoints.Length)
                {
                    // Finished crossing the screen
                    Destroy(gameObject);
                    return;
                }
                targetPoint = _waypoints[_currentWaypointIndex];
                toTarget = targetPoint - transform.position;
            }

            Vector3 moveDir = toTarget.normalized;
            if (moveDir.sqrMagnitude > 0.001f)
            {
                // Align creature facing along movement vector
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                
                // Add swimming fish wobble (tail/body sway)
                float wobble = Mathf.Sin((Time.time + _timeOffset) * wobbleFrequency) * wobbleAmplitude;
                Quaternion wobbleRot = Quaternion.Euler(0f, wobble * 18f, wobble * 6f);
                
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot * wobbleRot, Time.deltaTime * turnSpeed);
            }

            transform.position += transform.forward * (speed * Time.deltaTime);
        }
    }
}

