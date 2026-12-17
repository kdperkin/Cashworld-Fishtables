using UnityEngine;

namespace FishShooter.Environment
{
    /// <summary>
    /// The hyperspace tunnel shown while the background changes. CosmicBackdropDirector sets Intensity (0..1);
    /// the streaks speed up with it, so the jump builds, peaks while the worlds swap, then slows into the new one.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public class CosmicWarp : MonoBehaviour
    {
        [Range(0, 1)] public float intensity;
        public float maxSpeed = 3.2f;

        private Material _mat;
        private MeshRenderer _r;
        private float _travel;
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity"), TravelId = Shader.PropertyToID("_Travel");

        private void Awake()
        {
            _r = GetComponent<MeshRenderer>();
            _mat = _r.material;   // runtime copy
            _r.enabled = false;
        }

        public void SetIntensity(float k) { intensity = Mathf.Clamp01(k); }

        private void Update()
        {
            if (_mat == null) return;
            bool on = intensity > 0.001f;
            _r.enabled = on;
            if (!on) return;
            _travel += Time.deltaTime * (0.4f + intensity * intensity * maxSpeed);
            _mat.SetFloat(TravelId, _travel);
            _mat.SetFloat(IntensityId, intensity);
        }
    }
}
