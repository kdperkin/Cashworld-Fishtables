using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// The look of Lightning and Vortex characters: a glowing bubble with crackling bolts (Lightning)
    /// or green orbs spinning around it (Vortex), so players can spot them.
    /// </summary>
    public class VariantAura : MonoBehaviour
    {
        private FishVariant _variant;
        private Transform _bubble;
        private Transform[] _orbs;
        private Material _bubbleMat, _orbMat;
        private float _radius, _boltTimer;

        public static void Attach(FishCreature fish, FishVariant variant)
        {
            if (variant == FishVariant.Normal) return;
            var a = fish.gameObject.AddComponent<VariantAura>();
            a._variant = variant;
            a._radius = Mathf.Max(1.7f, fish.Radius * 1.7f);
            a.Build();
        }

        private void Build()
        {
            Color c = _variant == FishVariant.Lightning ? new Color(0.45f, 0.8f, 1f) : new Color(0.3f, 1f, 0.55f);

            var b = new GameObject("Aura");
            b.transform.SetParent(transform, false);
            b.AddComponent<MeshFilter>().sharedMesh = GalaxyFx.SphereMesh;
            var r = b.AddComponent<MeshRenderer>();
            _bubbleMat = GalaxyFx.GlowMaterial(c, 2.2f, 0.28f);
            r.sharedMaterial = _bubbleMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _bubble = b.transform;

            if (_variant == FishVariant.Vortex)
            {
                _orbMat = GalaxyFx.GlowMaterial(c, 5f);
                _orbs = new Transform[4];
                for (int i = 0; i < _orbs.Length; i++)
                {
                    var o = new GameObject("Orb" + i);
                    o.transform.SetParent(transform, false);
                    o.AddComponent<MeshFilter>().sharedMesh = GalaxyFx.SphereMesh;
                    var or = o.AddComponent<MeshRenderer>();
                    or.sharedMaterial = _orbMat;
                    or.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _orbs[i] = o.transform;
                }
            }
        }

        private void Update()
        {
            // keep the effect a fixed world size even though the parent is scaled/rotated
            Vector3 s = transform.lossyScale;
            float inv = 1f / Mathf.Max(0.0001f, (s.x + s.y + s.z) / 3f);
            float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.06f;
            _bubble.localScale = Vector3.one * (_radius * 2f * inv * pulse);

            if (_variant == FishVariant.Lightning)
            {
                _boltTimer -= Time.deltaTime;
                if (_boltTimer <= 0f)
                {
                    _boltTimer = Random.Range(0.12f, 0.3f);
                    Vector3 p = transform.position;
                    Vector3 a = p + (Vector3)(Random.insideUnitCircle.normalized * _radius);
                    Vector3 b = p + (Vector3)(Random.insideUnitCircle.normalized * _radius);
                    GalaxyFx.Bolt(a, b, new Color(0.6f, 0.9f, 1f), 0.12f, 0.15f, 6, 0.35f);
                }
            }
            else if (_orbs != null)
            {
                for (int i = 0; i < _orbs.Length; i++)
                {
                    float ang = Time.time * 5f + i * Mathf.PI * 0.5f;
                    Vector3 world = transform.position + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * _radius;
                    _orbs[i].position = world;
                    _orbs[i].localScale = Vector3.one * (0.45f * inv);
                }
            }
        }

        private void OnDestroy()
        {
            if (_bubbleMat != null) Destroy(_bubbleMat);
            if (_orbMat != null) Destroy(_orbMat);
        }
    }
}
