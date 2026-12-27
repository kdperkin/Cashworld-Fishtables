using UnityEngine;

namespace FishShooter.Environment
{
    [DisallowMultipleComponent]
    public class CosmicFloatingBob : MonoBehaviour
    {
        [Header("Floating / Bobbing")]
        [SerializeField] private float bobSpeed = 1.5f;
        [SerializeField] private float bobHeight = 0.35f;
        [SerializeField] private float swaySpeed = 1.0f;
        [SerializeField] private float swayAmount = 0.2f;

        [Header("Rotational Wave")]
        [SerializeField] private float pitchAngle = 4.0f;
        [SerializeField] private float rollAngle = 6.0f;
        [SerializeField] private float yawAngle = 3.0f;
        [SerializeField] private float rotationSpeed = 1.2f;

        private Vector3 _startPosition;
        private Quaternion _startRotation;
        private float _timeOffset;

        private void Start()
        {
            _startPosition = transform.position;
            _startRotation = transform.rotation;
            _timeOffset = Random.Range(0f, 100f);
        }

        private void Update()
        {
            float t = Time.time + _timeOffset;
            float yOffset = Mathf.Sin(t * bobSpeed) * bobHeight;
            float xOffset = Mathf.Cos(t * swaySpeed) * swayAmount;
            transform.position = _startPosition + new Vector3(xOffset, yOffset, 0f);

            float pitch = Mathf.Sin(t * rotationSpeed) * pitchAngle;
            float roll = Mathf.Cos(t * rotationSpeed * 0.8f) * rollAngle;
            float yaw = Mathf.Sin(t * rotationSpeed * 0.6f) * yawAngle;
            transform.rotation = _startRotation * Quaternion.Euler(pitch, yaw, roll);
        }

        public void SetParameters(float bSpeed, float bHeight, float rSpeed, float rAngle)
        {
            bobSpeed = bSpeed;
            bobHeight = bHeight;
            rotationSpeed = rSpeed;
            rollAngle = rAngle;
        }

        /// <summary>Re-applies the values set in the Inspector, from the component's right-click menu.</summary>
        [ContextMenu("Apply Inspector Values")]
        private void ApplyInspectorValues() => SetParameters(bobSpeed, bobHeight, rotationSpeed, rollAngle);
    }
}
