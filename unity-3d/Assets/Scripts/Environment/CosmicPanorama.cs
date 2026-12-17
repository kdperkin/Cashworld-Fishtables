using UnityEngine;

namespace FishShooter.Environment
{
    /// <summary>
    /// The curved screen that carries the painted Meshy backdrop. It builds its own mesh (an arc around the camera),
    /// sways very slowly so the painting moves against the planets and sky in front of it, and cross-fades between paintings.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class CosmicPanorama : MonoBehaviour
    {
        [Tooltip("Distance from the camera to the screen.")] public float radius = 150f;
        [Tooltip("How wide the arc is, in degrees.")] public float arcDegrees = 120f;
        public float bottom = -85f, top = 92f;
        [Tooltip("How far it sways (metres) so it moves against the planets.")] public float sway = 3f;
        public float swaySeconds = 70f;

        private Material _mat;
        private Vector3 _home;
        private bool _homeSet;
        private static readonly int MainTex = Shader.PropertyToID("_MainTex"), NextTex = Shader.PropertyToID("_NextTex"), BlendId = Shader.PropertyToID("_Blend");

        private void OnEnable()
        {
            GetComponent<MeshFilter>().sharedMesh = BuildArc();
            if (!_homeSet) { _home = transform.localPosition; _homeSet = true; }
        }

        private Material Mat()
        {
            if (_mat != null) return _mat;
            var r = GetComponent<MeshRenderer>();
            _mat = Application.isPlaying ? r.material : r.sharedMaterial;   // runtime copy in play mode, so the saved material never changes
            return _mat;
        }

        /// <summary>Show a painting now.</summary>
        public void Show(Texture tex)
        {
            var m = Mat(); if (m == null) return;
            m.SetTexture(MainTex, tex); m.SetTexture(NextTex, tex); m.SetFloat(BlendId, 0f);
        }

        /// <summary>Blend from one painting to another (s = 0..1).</summary>
        public void Blend(Texture from, Texture to, float s)
        {
            var m = Mat(); if (m == null) return;
            m.SetTexture(MainTex, from); m.SetTexture(NextTex, to); m.SetFloat(BlendId, s);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float a = Time.time * Mathf.PI * 2f / Mathf.Max(5f, swaySeconds);
            transform.localPosition = _home + new Vector3(Mathf.Sin(a) * sway, Mathf.Sin(a * 0.7f + 1f) * sway * 0.4f, 0f);
        }

        private Mesh BuildArc()
        {
            const int cols = 96, rows = 48;
            var v = new Vector3[(cols + 1) * (rows + 1)];
            var n = new Vector3[v.Length];
            var uv = new Vector2[v.Length];
            float half = arcDegrees * 0.5f * Mathf.Deg2Rad;
            for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= cols; x++)
                {
                    float u = x / (float)cols, w = y / (float)rows;
                    float ang = Mathf.Lerp(-half, half, u);
                    var dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                    int i = y * (cols + 1) + x;
                    v[i] = dir * radius + Vector3.up * Mathf.Lerp(bottom, top, w);
                    n[i] = -dir;                       // facing the camera
                    uv[i] = new Vector2(u, w);
                }
            var tri = new int[cols * rows * 6];
            int k = 0;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    int i = y * (cols + 1) + x;
                    tri[k++] = i; tri[k++] = i + cols + 1; tri[k++] = i + 1;
                    tri[k++] = i + 1; tri[k++] = i + cols + 1; tri[k++] = i + cols + 2;
                }
            var m = new Mesh { name = "CosmicPanoramaArc", hideFlags = HideFlags.DontSave, vertices = v, normals = n, uv = uv, triangles = tri };
            m.bounds = new Bounds(Vector3.forward * radius * 0.5f, Vector3.one * radius * 3f);
            return m;
        }
    }
}
