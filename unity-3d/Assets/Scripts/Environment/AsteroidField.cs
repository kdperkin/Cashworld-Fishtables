using System.Collections.Generic;
using FishShooter.Gameplay;
using UnityEngine;

namespace FishShooter.Environment
{
    /// <summary>
    /// Front layer: small, broken-up asteroids drifting between the camera and the fish.
    /// Chunks and pebbles keep to the top and the two sides; only tiny crumbs cross the middle, so characters stay
    /// easy to see. The cannon area at the bottom is left clear. The rocks have no colliders, so shots, taps and
    /// target lock go straight through them. Cosmetic only. Turn it all off with AsteroidField.Enabled = false.
    /// </summary>
    public class AsteroidField : MonoBehaviour
    {
        public static bool Enabled = true;

        private const int Shapes = 7, LooseCrumbs = 22;
        private const float Edge = 0.14f;              // how far past the screen edge a rock goes before it wraps

        private class Rock
        {
            public Transform T;
            public Vector2 Home;                       // place on screen, 0 to 1
            public float Depth, Drift, Bob, Seed, Spin;
            public Vector3 Axis;
        }

        private readonly List<Rock> _rocks = new List<Rock>();
        private readonly List<Object> _made = new List<Object>();
        private Camera _cam;
        private System.Random _rng;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!Enabled || Object.FindAnyObjectByType<PlayerCannon>() == null) return;   // fish-table scene only
            new GameObject("AsteroidField").AddComponent<AsteroidField>();
        }

        private float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        private void Start()
        {
            _cam = Camera.main;
            _rng = new System.Random(4127);

            var grain = Grain(out var cracks);
            var mats = new[]
            {
                Stone(grain, cracks, new Color(0.50f, 0.42f, 0.60f), new Color(0.75f, 0.16f, 0.62f)),   // violet, pink in the cracks
                Stone(grain, cracks, new Color(0.60f, 0.42f, 0.32f), new Color(0.30f, 0.09f, 0.02f)),   // rusty brown, embers
                Stone(grain, cracks, new Color(0.27f, 0.33f, 0.47f), new Color(0.10f, 0.80f, 0.82f))    // dark slate, teal like the crystal rocks
            };
            var meshes = new Mesh[Shapes];
            for (int i = 0; i < Shapes; i++) meshes[i] = Broken(i < 3 ? 2 : 1);

            // broken clusters: a chunk, the pieces that came off it, and crumbs
            Cluster(meshes, mats, new Vector2(0.10f, 0.88f), 0.006f, 0.52f);
            Cluster(meshes, mats, new Vector2(0.48f, 0.94f), 0.006f, 0.38f);
            Cluster(meshes, mats, new Vector2(0.86f, 0.89f), 0.006f, 0.50f);
            Cluster(meshes, mats, new Vector2(0.035f, 0.56f), 0f, 0.44f);
            Cluster(meshes, mats, new Vector2(0.955f, 0.27f), 0f, 0.42f);     // under the skill buttons, clear of the console

            for (int i = 0; i < LooseCrumbs; i++)
                Add(meshes, mats, new Vector2(R(-Edge, 1f + Edge), R(0.34f, 0.97f)), R(9f, 13f), R(0.025f, 0.06f), R(0.008f, 0.02f), R(0.01f, 0.03f));
        }

        private void Cluster(Mesh[] meshes, Material[] mats, Vector2 at, float drift, float size)
        {
            float depth = R(9.5f, 12f);
            Add(meshes, mats, at, depth, size, drift, 0.012f, true);
            for (int i = 0; i < 6; i++)
                Add(meshes, mats, at + Around(0.045f, 0.10f), depth + R(-1f, 1f), size * R(0.18f, 0.42f), drift, R(0.008f, 0.02f));
            for (int i = 0; i < 7; i++)
                Add(meshes, mats, at + Around(0.03f, 0.13f), depth + R(-1.5f, 1.5f), size * R(0.05f, 0.13f), drift, R(0.01f, 0.03f));
        }

        private Vector2 Around(float near, float far)
        {
            float a = R(0f, Mathf.PI * 2f), d = R(near, far);
            return new Vector2(Mathf.Cos(a) * d * 0.8f, Mathf.Sin(a) * d);
        }

        private void Add(Mesh[] meshes, Material[] mats, Vector2 at, float depth, float radius, float drift, float bob, bool big = false)
        {
            var go = new GameObject("Asteroid");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = meshes[big ? _rng.Next(0, 3) : _rng.Next(3, Shapes)];
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mats[_rng.Next(mats.Length)];
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.localScale = new Vector3(R(0.8f, 1.2f), R(0.75f, 1.05f), R(0.8f, 1.1f)) * radius;
            go.transform.rotation = Quaternion.Euler(R(0, 360), R(0, 360), R(0, 360));
            _rocks.Add(new Rock
            {
                T = go.transform, Home = at, Depth = depth, Drift = drift, Bob = bob, Seed = R(0f, 50f),
                Spin = big ? R(5f, 9f) : R(12f, 40f),
                Axis = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1) + 0.01f).normalized
            });
        }

        private void LateUpdate()
        {
            if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
            float t = Time.time, span = 1f + Edge * 2f;
            foreach (var r in _rocks)
            {
                float x = r.Home.x + Mathf.Sin(t * 0.21f + r.Seed) * r.Bob * 0.6f;
                if (r.Drift != 0f) x = Mathf.Repeat(r.Home.x + t * r.Drift + Edge, span) - Edge;
                float y = r.Home.y + Mathf.Sin(t * 0.33f + r.Seed * 2f) * r.Bob;
                r.T.position = _cam.ViewportToWorldPoint(new Vector3(x, y, r.Depth));   // fits phones and wide screens alike
                r.T.Rotate(r.Axis, r.Spin * Time.deltaTime, Space.Self);
            }
        }

        private Material Stone(Texture2D grain, Texture2D cracks, Color c, Color glow)
        {
            var m = RuntimeMaterials.New("GlowLit", "Universal Render Pipeline/Lit");
            m.SetTexture("_BaseMap", grain);
            m.SetColor("_BaseColor", c);
            m.SetTexture("_EmissionMap", cracks);
            m.SetColor("_EmissionColor", glow);        // stays under the bloom threshold, so only the action glows
            m.SetFloat("_Smoothness", 0.12f);
            m.enableInstancing = true;
            _made.Add(m);
            return m;
        }

        /// <summary>Speckled stone with a network of dark cracks, and a second texture that lights some of the cracks.</summary>
        private Texture2D Grain(out Texture2D cracks)
        {
            const int n = 128, cells = 15;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            cracks = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var seeds = new Vector2[cells];
            for (int i = 0; i < cells; i++) seeds[i] = new Vector2(R(0f, 1f), R(0f, 1f));
            var px = new Color[n * n];
            var lit = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float wob = (Mathf.PerlinNoise(x * 0.09f, y * 0.09f + 3f) - 0.5f) * 0.07f;
                    var p = new Vector2(x / (float)n + wob, y / (float)n - wob);
                    float d1 = 9f, d2 = 9f;                       // nearest two plates; a crack runs where they meet
                    foreach (var c in seeds)
                    {
                        float dx = Mathf.Abs(p.x - c.x), dy = Mathf.Abs(p.y - c.y);
                        dx = Mathf.Min(dx, Mathf.Abs(1f - dx)); dy = Mathf.Min(dy, Mathf.Abs(1f - dy));
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                    }
                    float crack = 1f - Mathf.Clamp01((d2 - d1) / 0.028f);
                    float v = 0.50f + 0.45f * Mathf.PerlinNoise(x * 0.055f, y * 0.055f) + 0.3f * (Mathf.PerlinNoise(x * 0.21f + 9f, y * 0.21f) - 0.5f) + R(-0.08f, 0.08f);
                    v = Mathf.Clamp01(v * (1f - 0.8f * crack));
                    px[y * n + x] = new Color(v, v, v, 1f);
                    float on = Mathf.Clamp01((Mathf.PerlinNoise(x * 0.03f + 20f, y * 0.03f + 11f) - 0.42f) / 0.2f);   // only some cracks are lit
                    float g = crack * crack * on;
                    lit[y * n + x] = new Color(g, g, g, 1f);
                }
            tex.SetPixels(px); tex.Apply();
            cracks.SetPixels(lit); cracks.Apply();
            _made.Add(tex); _made.Add(cracks);
            return tex;
        }

        /// <summary>A lumpy ball with flat pieces sheared off it, so it reads as broken rock.</summary>
        private Mesh Broken(int detail)
        {
            var tris = new List<Vector3>();
            Ico(tris, detail);
            float o = R(0f, 90f), lump = R(0.18f, 0.32f);
            var cuts = new Vector4[9];
            for (int i = 0; i < cuts.Length; i++)
            {
                var d = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1) + 0.01f).normalized;
                cuts[i] = new Vector4(d.x, d.y, d.z, R(0.52f, 0.86f));
            }
            for (int i = 0; i < tris.Count; i++)
            {
                Vector3 p = tris[i];
                float n = Mathf.PerlinNoise(p.x * 1.7f + o, p.y * 1.7f + o) + Mathf.PerlinNoise(p.y * 1.7f + o, p.z * 1.7f + o + 5f) - 1f;
                p *= 1f + n * lump * 2f;
                foreach (var c in cuts)
                {
                    float over = p.x * c.x + p.y * c.y + p.z * c.z - c.w;
                    if (over > 0f) p -= new Vector3(c.x, c.y, c.z) * over;
                }
                tris[i] = p;
            }
            var idx = new int[tris.Count];
            var nor = new Vector3[tris.Count];
            var uv = new Vector2[tris.Count];
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 f = Vector3.Cross(tris[i + 1] - tris[i], tris[i + 2] - tris[i]).normalized;
                float ax = Mathf.Abs(f.x), ay = Mathf.Abs(f.y), az = Mathf.Abs(f.z);
                for (int k = 0; k < 3; k++)
                {
                    int j = i + k;
                    Vector3 p = tris[j];
                    idx[j] = j;
                    nor[j] = (f * 0.8f + p.normalized * 0.2f).normalized;      // hard edges, slightly worn
                    uv[j] = (ax > ay && ax > az ? new Vector2(p.y, p.z) : ay > az ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y)) * 0.6f;
                }
            }
            var m = new Mesh { name = "BrokenAsteroid" };
            m.SetVertices(tris);
            m.SetNormals(nor);
            m.SetUVs(0, uv);
            m.SetTriangles(idx, 0);
            m.RecalculateBounds();
            _made.Add(m);
            return m;
        }

        private static void Ico(List<Vector3> o, int detail)
        {
            float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var v = new[]
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
            };
            int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                        3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int i = 0; i < f.Length; i += 3) Split(o, v[f[i]].normalized, v[f[i + 1]].normalized, v[f[i + 2]].normalized, detail);
        }

        private static void Split(List<Vector3> o, Vector3 a, Vector3 b, Vector3 c, int n)
        {
            if (n == 0)
            {
                // always wound to face outward
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a) < 0f) { var s = b; b = c; c = s; }
                o.Add(a); o.Add(b); o.Add(c);
                return;
            }
            Vector3 ab = ((a + b) * 0.5f).normalized, bc = ((b + c) * 0.5f).normalized, ca = ((c + a) * 0.5f).normalized;
            Split(o, a, ab, ca, n - 1); Split(o, ab, b, bc, n - 1); Split(o, ca, bc, c, n - 1); Split(o, ab, bc, ca, n - 1);
        }

        private void OnDestroy() { foreach (var x in _made) if (x != null) Destroy(x); }
    }
}
