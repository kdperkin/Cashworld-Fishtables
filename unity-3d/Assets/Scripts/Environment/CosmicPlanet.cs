using UnityEngine;

namespace FishShooter.Environment
{
    /// <summary>
    /// A far-away planet (and optional ring) behind the cosmic ocean. Looks come from the fields below, so every planet
    /// shares two materials. It turns slowly on its tilted axis and drifts a little. Fade is driven by CosmicBackdropDirector.
    /// </summary>
    [ExecuteAlways]
    public class CosmicPlanet : MonoBehaviour
    {
        public enum Style { Gas = 0, Rocky = 1, Lava = 2, Ice = 3 }

        public Material planetMaterial;
        public Material ringMaterial;
        public Style style = Style.Gas;
        public Color colorA = new Color(0.2f, 0.1f, 0.05f), colorB = new Color(0.85f, 0.55f, 0.25f), colorC = new Color(1f, 0.9f, 0.7f);
        public Color atmosphere = new Color(0.6f, 0.8f, 1f);
        public float seed = 1f;
        [Tooltip("Degrees per second around its own axis.")] public float spin = 3f;
        [Tooltip("How much it drifts up and down, in metres.")] public float drift = 1.2f;
        [Range(0, 1)] public float haze = 0.3f;
        public Color hazeColor = new Color(0.05f, 0.15f, 0.4f);

        public bool ring;
        public Color ringA = new Color(0.9f, 0.75f, 0.5f), ringB = new Color(0.6f, 0.45f, 0.3f);
        public float ringInner = 1.35f, ringOuter = 2.3f;
        public Vector3 ringTilt = new Vector3(16f, 0f, 14f);

        [Range(0, 1)] public float fade = 1f;

        private MeshRenderer _body, _ring;
        private Transform _spinner;
        private MaterialPropertyBlock _mpb;
        private Vector3 _home;
        private bool _homeSet;
        private static Mesh _sphere;

        private void OnEnable()
        {
            BuildParts();
            if (!_homeSet) { _home = transform.localPosition; _homeSet = true; }
            Apply();
        }

        private void OnValidate() { if (isActiveAndEnabled) { BuildParts(); Apply(); } }

        public void SetFade(float f)
        {
            fade = Mathf.Clamp01(f);
            bool show = fade > 0.001f;
            if (_body != null) _body.enabled = show;
            if (_ring != null) _ring.enabled = show && ring;
            Apply();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (_spinner != null) _spinner.Rotate(Vector3.up, spin * Time.deltaTime, Space.Self);
            float t = Time.time * 0.05f + seed * 2.1f;
            transform.localPosition = _home + new Vector3(Mathf.Sin(t * 0.7f) * drift * 1.5f, Mathf.Sin(t) * drift, 0f);
        }

        private void BuildParts()
        {
            // body: a child so the ring keeps its own tilt while the surface spins
            _spinner = transform.Find("Body");
            if (_spinner == null)
            {
                var b = new GameObject("Body");
                b.hideFlags = HideFlags.DontSave;
                b.transform.SetParent(transform, false);
                b.transform.localRotation = Quaternion.Euler(0f, 0f, 14f + seed * 7f % 20f);
                b.AddComponent<MeshFilter>();
                b.AddComponent<MeshRenderer>();
                _spinner = b.transform;
            }
            _spinner.GetComponent<MeshFilter>().sharedMesh = Sphere();
            _body = _spinner.GetComponent<MeshRenderer>();
            _body.sharedMaterial = planetMaterial;
            _body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _body.receiveShadows = false;

            var rt = transform.Find("Ring");
            if (ring)
            {
                if (rt == null)
                {
                    var r = new GameObject("Ring");
                    r.hideFlags = HideFlags.DontSave;
                    r.transform.SetParent(transform, false);
                    r.AddComponent<MeshFilter>();
                    r.AddComponent<MeshRenderer>();
                    rt = r.transform;
                }
                rt.localRotation = Quaternion.Euler(ringTilt);
                rt.GetComponent<MeshFilter>().sharedMesh = Annulus(ringInner, ringOuter);
                _ring = rt.GetComponent<MeshRenderer>();
                _ring.sharedMaterial = ringMaterial;
                _ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ring.receiveShadows = false;
            }
            else if (rt != null)
            {
                if (Application.isPlaying) Destroy(rt.gameObject); else DestroyImmediate(rt.gameObject);
                _ring = null;
            }
        }

        private void Apply()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (_body != null)
            {
                _mpb.Clear();
                _mpb.SetColor("_ColorA", colorA); _mpb.SetColor("_ColorB", colorB); _mpb.SetColor("_ColorC", colorC);
                _mpb.SetColor("_Atmo", atmosphere); _mpb.SetFloat("_Style", (float)style); _mpb.SetFloat("_Seed", seed);
                _mpb.SetColor("_Haze", hazeColor); _mpb.SetFloat("_HazeAmt", haze); _mpb.SetFloat("_Fade", fade);
                _body.SetPropertyBlock(_mpb);
            }
            if (_ring != null)
            {
                _mpb.Clear();
                _mpb.SetColor("_ColorA", ringA); _mpb.SetColor("_ColorB", ringB); _mpb.SetFloat("_Seed", seed);
                _mpb.SetColor("_Haze", hazeColor); _mpb.SetFloat("_HazeAmt", haze); _mpb.SetFloat("_Fade", fade);
                _ring.SetPropertyBlock(_mpb);
            }
        }

        private static Mesh Sphere()
        {
            if (_sphere != null) return _sphere;
            const int lon = 72, lat = 48;
            var v = new Vector3[(lon + 1) * (lat + 1)];
            var uv = new Vector2[v.Length];
            for (int y = 0; y <= lat; y++)
                for (int x = 0; x <= lon; x++)
                {
                    float a = x / (float)lon * Mathf.PI * 2f, b = y / (float)lat * Mathf.PI;
                    v[y * (lon + 1) + x] = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a)) * 0.5f;
                    uv[y * (lon + 1) + x] = new Vector2(x / (float)lon, 1f - y / (float)lat);
                }
            var tri = new int[lon * lat * 6];
            int k = 0;
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int i = y * (lon + 1) + x;
                    tri[k++] = i; tri[k++] = i + 1; tri[k++] = i + lon + 1;
                    tri[k++] = i + 1; tri[k++] = i + lon + 2; tri[k++] = i + lon + 1;
                }
            _sphere = new Mesh { name = "CosmicPlanetSphere", hideFlags = HideFlags.DontSave, vertices = v, uv = uv, triangles = tri };
            _sphere.RecalculateNormals();
            _sphere.RecalculateBounds();
            return _sphere;
        }

        private static Mesh Annulus(float inner, float outer)
        {
            const int seg = 160;
            var v = new Vector3[(seg + 1) * 2];
            var uv = new Vector2[v.Length];
            for (int s = 0; s <= seg; s++)
            {
                float a = s / (float)seg * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.5f;
                v[s * 2] = d * inner; v[s * 2 + 1] = d * outer;
                uv[s * 2] = new Vector2(0f, s / (float)seg); uv[s * 2 + 1] = new Vector2(1f, s / (float)seg);
            }
            var tri = new int[seg * 6];
            for (int s = 0, k = 0; s < seg; s++)
            {
                int i = s * 2;
                tri[k++] = i; tri[k++] = i + 1; tri[k++] = i + 2;
                tri[k++] = i + 1; tri[k++] = i + 3; tri[k++] = i + 2;
            }
            var m = new Mesh { name = "CosmicRing", hideFlags = HideFlags.DontSave, vertices = v, uv = uv, triangles = tri };
            m.RecalculateBounds();
            return m;
        }
    }
}
