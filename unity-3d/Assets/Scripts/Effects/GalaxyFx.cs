using System.Collections.Generic;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Procedural visual effects for Galaxy Raid: flashes, lightning bolts, beams, coin bursts and camera shake.
    /// Everything is built in code, so no art files are needed.
    /// </summary>
    public static class GalaxyFx
    {
        private static Mesh _sphere;
        private static Material _coin;

        public static Mesh SphereMesh
        {
            get
            {
                if (_sphere == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    _sphere = tmp.GetComponent<MeshFilter>().sharedMesh;
                    Object.Destroy(tmp);
                }
                return _sphere;
            }
        }

        public static Material GlowMaterial(Color color, float emission, float alpha = 1f)
        {
            // Copy a template material from Resources: a web build drops shaders that are only looked up by name.
            var m = RuntimeMaterials.New(alpha < 0.999f ? "GlowLitTransparent" : "GlowLit", "Universal Render Pipeline/Lit");
            if (alpha < 0.999f)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3100;
            }
            var c = color; c.a = alpha;
            m.SetColor("_BaseColor", c);
#if UNITY_WEBGL && !UNITY_EDITOR
            // The web build draws without the HDR glow, so strong emission turns every orb flat white.
            // Keep the brightness just under white so the colour still shows.
            emission = Mathf.Min(emission, 1.1f);
#endif
            m.SetColor("_EmissionColor", color * emission);
            m.EnableKeyword("_EMISSION");
            return m;
        }

        public static Material LineMaterial(Color color)
        {
            var m = RuntimeMaterials.New("Line", "Sprites/Default");
            m.color = color;
            return m;
        }

        // ---------------- Screen helpers ----------------

        public static bool OnScreen(Vector3 world, float margin = 0.02f)
        {
            var cam = Camera.main;
            if (cam == null) return true;
            var v = cam.WorldToViewportPoint(world);
            return v.z > 0f && v.x > margin && v.x < 1f - margin && v.y > margin && v.y < 1f - margin;
        }

        public static List<FishCreature> AliveOnScreen()
        {
            var list = new List<FishCreature>();
            foreach (var f in FishCreature.Active)
                if (f != null && !f.IsDead && OnScreen(f.transform.position)) list.Add(f);
            return list;
        }

        /// <summary>World point on the swim plane (z = 0) for a viewport position.</summary>
        public static Vector3 ViewportToLane(float x, float y)
        {
            var cam = Camera.main;
            if (cam == null) return Vector3.zero;
            var ray = cam.ViewportPointToRay(new Vector3(x, y, 0f));
            var plane = new Plane(-cam.transform.forward, Vector3.zero);
            return plane.Raycast(ray, out float d) ? ray.GetPoint(d) : Vector3.zero;
        }

        // ---------------- Effects ----------------

        public static void Flash(Vector3 pos, float radius, Color color, float duration = 0.5f, float emission = 4f)
        {
            // Flashes now play the CashWorld effect art (jackpot / vortex / singularity by colour) instead of a glowing ball.
            CasinoFx.Burst(pos, radius, color, duration);
        }

        /// <summary>The old glowing-ball flash, kept in case it is wanted somewhere.</summary>
        public static void FlashBall(Vector3 pos, float radius, Color color, float duration = 0.5f, float emission = 4f)
        {
            var go = new GameObject("FX_Flash");
            go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = SphereMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = GlowMaterial(color, emission, 0.55f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<FxFlash>().Init(radius, duration);
        }

        /// <summary>A small target reticle (ring) at a tapped point. Faces the camera, fades out quickly.</summary>
        public static void TapTarget(Vector3 pos, Color color, float radius = 0.7f, float duration = 0.35f)
        {
            var go = new GameObject("FX_TapTarget");
            go.transform.position = pos;
            var cam = Camera.main;
            if (cam != null) go.transform.rotation = cam.transform.rotation;
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.sharedMaterial = LineMaterial(color);
            lr.numCapVertices = 2;
            lr.startWidth = lr.endWidth = 0.07f;
            lr.startColor = lr.endColor = color;
            const int seg = 28;
            lr.positionCount = seg;
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            go.AddComponent<FxFade>().Init(duration, lr);
        }

        public static void Bolt(Vector3 a, Vector3 b, Color color, float width = 0.25f, float duration = 0.35f, int segments = 10, float jitter = 0.9f)
        {
            var go = new GameObject("FX_Bolt");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = LineMaterial(color);
            lr.positionCount = segments + 1;
            lr.startWidth = width;
            lr.endWidth = width * 0.6f;
            lr.startColor = color;
            lr.endColor = Color.white;
            lr.numCapVertices = 2;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 p = Vector3.Lerp(a, b, t);
                if (i > 0 && i < segments) p += (Vector3)(Random.insideUnitCircle * jitter);
                lr.SetPosition(i, p);
            }
            go.AddComponent<FxFade>().Init(duration, lr);
        }

        public static GameObject Beam(Vector3 from, Vector3 to, Color color, float width, float duration)
        {
            var go = new GameObject("FX_Beam");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = LineMaterial(color);
            lr.positionCount = 2;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.startWidth = width;
            lr.endWidth = width * 1.4f;
            lr.startColor = Color.white;
            lr.endColor = color;
            lr.numCapVertices = 6;
            go.AddComponent<FxFade>().Init(duration, lr);
            return go;
        }

        private static Mesh _coinMesh;

        /// <summary>A round coin (a flat cylinder), so coins read as 3D discs that catch the light as they tumble.</summary>
        public static Mesh CoinMesh
        {
            get
            {
                if (_coinMesh == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    _coinMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                    Object.Destroy(tmp);
                }
                return _coinMesh;
            }
        }

        /// <summary>Shiny gold for the 3D coins: metallic, smooth, with a little glow so they show on a dark scene.</summary>
        public static Material CoinMaterial
        {
            get
            {
                if (_coin == null)
                {
                    _coin = GlowMaterial(new Color(1f, 0.78f, 0.16f), 1.1f);
                    if (_coin.HasProperty("_Metallic")) _coin.SetFloat("_Metallic", 1f);
                    if (_coin.HasProperty("_Smoothness")) _coin.SetFloat("_Smoothness", 0.85f);
                }
                return _coin;
            }
        }

        /// <summary>A burst of 3D gold coins that fly out, tumble, hang, then stream to the player's cannon.</summary>
        public static void CoinBurst(Vector3 pos, int count)
        {
            count = Mathf.Clamp(count, 10, 60);
            var mat = CoinMaterial;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("FX_Coin");
                go.transform.position = pos;
                go.transform.localScale = new Vector3(0.55f, 0.05f, 0.55f);     // a disc: 0.55 wide, 0.1 thick
                go.transform.rotation = Random.rotation;
                go.AddComponent<MeshFilter>().sharedMesh = CoinMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.AddComponent<FxCoin>().Init(Random.insideUnitSphere * 7f + Vector3.up * 5f);
            }
        }

        public static void Shake(float strength, float duration)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var s = cam.GetComponent<FxCameraShake>();
            if (s == null) s = cam.gameObject.AddComponent<FxCameraShake>();
            s.Kick(strength, duration);
        }
    }

    // ---------------- Small effect components ----------------

    public class FxFlash : MonoBehaviour
    {
        private float _radius, _duration, _t;
        private Material _mat;
        private Color _base, _emit;

        public void Init(float radius, float duration)
        {
            _radius = radius;
            _duration = Mathf.Max(0.05f, duration);
            _mat = GetComponent<Renderer>().sharedMaterial;
            _base = _mat.GetColor("_BaseColor");
            _emit = _mat.GetColor("_EmissionColor");
            transform.localScale = Vector3.one * 0.2f;
        }

        private void Update()
        {
            _t += Time.deltaTime / _duration;
            float grow = Mathf.Sin(Mathf.Clamp01(_t * 1.6f) * Mathf.PI * 0.5f);
            transform.localScale = Vector3.one * (_radius * 2f * grow);
            float fade = 1f - Mathf.Clamp01((_t - 0.35f) / 0.65f);
            var c = _base; c.a = _base.a * fade;
            _mat.SetColor("_BaseColor", c);
            _mat.SetColor("_EmissionColor", _emit * fade);
            if (_t >= 1f) { Destroy(_mat); Destroy(gameObject); }
        }
    }

    public class FxFade : MonoBehaviour
    {
        private float _duration, _t;
        private LineRenderer _lr;
        private Color _a, _b;
        private float _w0, _w1;

        public void Init(float duration, LineRenderer lr)
        {
            _duration = Mathf.Max(0.05f, duration);
            _lr = lr;
            _a = lr.startColor; _b = lr.endColor;
            _w0 = lr.startWidth; _w1 = lr.endWidth;
        }

        private void Update()
        {
            _t += Time.deltaTime / _duration;
            float k = 1f - Mathf.Clamp01(_t);
            if (_lr != null)
            {
                var a = _a; a.a *= k; var b = _b; b.a *= k;
                _lr.startColor = a; _lr.endColor = b;
                _lr.startWidth = _w0 * (0.4f + 0.6f * k);
                _lr.endWidth = _w1 * (0.4f + 0.6f * k);
            }
            if (_t >= 1f)
            {
                if (_lr != null) Destroy(_lr.sharedMaterial);
                Destroy(gameObject);
            }
        }
    }

    // A coin bursts out of the catch, hangs for a moment, then flies into the catcher's cannon (handoff: coins fly to the seat).
    public class FxCoin : MonoBehaviour
    {
        private const float Burst = 0.35f, Fly = 0.55f;
        private static PlayerCannon _cannon;
        private Vector3 _v, _from, _ctrl;
        private float _t;
        private bool _flying;

        public void Init(Vector3 velocity) { _v = velocity; }

        private void Update()
        {
            _t += Time.deltaTime;
            transform.Rotate(540f * Time.deltaTime, 0f, 300f * Time.deltaTime, Space.Self);   // tumble end over end, like a flipped coin
            if (_t < Burst)
            {
                _v += Vector3.down * 14f * Time.deltaTime;
                _v *= 1f - 3f * Time.deltaTime;                       // slows to a hang before the flight
                transform.position += _v * Time.deltaTime;
                return;
            }
            if (!_flying)
            {
                _flying = true;
                if (_cannon == null) _cannon = Object.FindAnyObjectByType<PlayerCannon>();
                _from = transform.position;
                _ctrl = _from + Vector3.up * Random.Range(1.5f, 3.5f) + Random.insideUnitSphere * 1.5f;
            }
            Vector3 to = _cannon != null ? _cannon.MuzzlePosition : _from + Vector3.down * 10f;
            float k = Mathf.Clamp01((_t - Burst) / Fly);
            float e = k * k;                                           // speeds up into the cannon
            Vector3 a = Vector3.Lerp(_from, _ctrl, e), b = Vector3.Lerp(_ctrl, to, e);
            transform.position = Vector3.Lerp(a, b, e);
            transform.localScale = Vector3.Lerp(new Vector3(0.45f, 0.45f, 0.12f), new Vector3(0.2f, 0.2f, 0.06f), k);
            if (k >= 1f) Destroy(gameObject);
        }
    }

    public class FxCameraShake : MonoBehaviour
    {
        private Vector3 _home;
        private bool _hasHome;
        private float _strength, _left;

        public void Kick(float strength, float duration)
        {
            if (!_hasHome) { _home = transform.localPosition; _hasHome = true; }
            _strength = Mathf.Max(_strength, strength);
            _left = Mathf.Max(_left, duration);
        }

        private void LateUpdate()
        {
            if (!_hasHome) return;
            if (_left > 0f)
            {
                _left -= Time.deltaTime;
                transform.localPosition = _home + (Vector3)(Random.insideUnitCircle * _strength);
                _strength = Mathf.MoveTowards(_strength, 0f, Time.deltaTime * _strength * 2f);
            }
            else
            {
                transform.localPosition = _home;
                _strength = 0f;
            }
        }
    }
}
