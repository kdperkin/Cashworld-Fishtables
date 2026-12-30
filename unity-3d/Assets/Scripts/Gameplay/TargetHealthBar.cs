using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// A small health bar above a character, shown once a shot has hit it without catching it (server play).
    /// It is a picture only: the server decides every catch. The bar follows the character and faces the camera.
    /// </summary>
    public class TargetHealthBar : MonoBehaviour
    {
        private FishCreature _fish;
        private Transform _fill;
        private Material _fillMat;
        private float _width = 1.6f;
        private const float Height = 0.16f;

        public static TargetHealthBar Attach(FishCreature fish)
        {
            var go = new GameObject("TargetHealthBar");
            var bar = go.AddComponent<TargetHealthBar>();
            bar._fish = fish;
            bar._width = Mathf.Clamp(fish.VisualSize() * 0.8f, 1.0f, 4.0f);
            bar.MakeQuad("Back", new Color(0.04f, 0.02f, 0.08f, 0.85f), new Vector3(bar._width + 0.1f, Height + 0.1f, 1f), 0f, out _);
            bar._fill = bar.MakeQuad("Fill", new Color(0.3f, 0.9f, 0.4f, 1f), new Vector3(bar._width, Height, 1f), -0.01f, out bar._fillMat);
            return bar;
        }

        private Transform MakeQuad(string name, Color color, Vector3 scale, float z, out Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            var col = q.GetComponent<Collider>();
            if (col != null) Destroy(col);
            q.transform.SetParent(transform, false);
            q.transform.localPosition = new Vector3(0f, 0f, z);
            q.transform.localScale = scale;
            mat = RuntimeMaterials.New("GlowLitTransparent", "Universal Render Pipeline/Unlit");
            Paint(mat, color);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return q.transform;
        }

        private static void Paint(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 1.5f);
        }

        /// <summary>value = 0..1, the share of the bar that is left.</summary>
        public void Set(float value)
        {
            value = Mathf.Clamp01(value);
            if (_fill == null) return;
            _fill.localScale = new Vector3(_width * value, Height, 1f);
            _fill.localPosition = new Vector3(-_width * (1f - value) * 0.5f, 0f, -0.01f);
            Paint(_fillMat, value > 0.5f ? new Color(0.3f, 0.9f, 0.4f, 1f) : value > 0.25f ? new Color(1f, 0.8f, 0.2f, 1f) : new Color(1f, 0.3f, 0.22f, 1f));
        }

        private void LateUpdate()
        {
            if (_fish == null || _fish.IsDead) { Destroy(gameObject); return; }
            var cam = Camera.main;
            Vector3 up = cam != null ? cam.transform.up : Vector3.up;
            transform.position = _fish.transform.position + up * (_fish.VisualSize() * 0.5f + 0.45f);
            if (cam != null) transform.rotation = cam.transform.rotation;
        }
    }
}
