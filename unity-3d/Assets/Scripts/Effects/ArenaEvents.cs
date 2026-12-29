using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Layer 2 (shadows, rings and auras): a turning magic ring under special characters (the ones that can trigger
    /// the Awaken power-up, plus large and boss characters), in the character's own glow colour.
    /// Two rings turning opposite ways, flat behind the character. Cosmetic only; no effect on hit areas.
    /// </summary>
    public class MagicRing : MonoBehaviour
    {
        private static Sprite _outer, _inner;
        private Transform _a, _b;
        private float _size;

        public static void Attach(FishCreature fish)
        {
            if (!LayerStyle.Enabled || fish == null || fish.GetComponent<MagicRing>() != null) return;
            var d = fish.Def;
            if (d == null) return;
            bool special = d.PowerUp || d.Tier == CharacterTier.Large || d.Tier == CharacterTier.Boss;
            if (!special) return;
            var m = fish.gameObject.AddComponent<MagicRing>();
            m._size = Mathf.Max(2f, fish.Radius * (d.IsBoss ? 2.4f : 2.8f));
            m.Build(d.Glow);
        }

        private void Build(Color glow)
        {
            if (_outer == null) { _outer = RingSprite(12, 0.82f, 0.9f); _inner = RingSprite(6, 0.62f, 0.68f); }
            var c = glow; c.a = 0.75f;
            _a = Make("MagicRingOuter", _outer, c);
            var c2 = Color.Lerp(glow, Color.white, 0.35f); c2.a = 0.55f;
            _b = Make("MagicRingInner", _inner, c2);
        }

        private Transform Make(string name, Sprite s, Color c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.color = c;
            sr.sortingOrder = -4;
            return go.transform;
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || _a == null) return;
            float inv = 1f / Mathf.Max(0.001f, Mathf.Abs(transform.lossyScale.x));
            Vector3 behind = transform.position + cam.transform.forward * 1.0f;
            float t = Time.time;
            _a.position = behind; _b.position = behind;
            _a.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, t * 40f);
            _b.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, -t * 70f);
            float pulse = 1f + 0.05f * Mathf.Sin(t * 4f);
            _a.localScale = Vector3.one * _size * pulse * inv;
            _b.localScale = Vector3.one * _size * inv;
        }

        // A thin glowing ring with evenly spaced bright runes, white so it can be tinted.
        private static Sprite RingSprite(int runes, float r0, float r1)
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float mid = (r0 + r1) * 0.5f, half = (r1 - r0) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float band = Mathf.Clamp01(1f - Mathf.Abs(r - mid) / (half * 2.2f));
                    float glow = Mathf.Clamp01(1f - Mathf.Abs(r - mid) / (half * 6f)) * 0.35f;
                    float ang = Mathf.Atan2(v, u) / (Mathf.PI * 2f) * runes;
                    float rune = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(ang - Mathf.Round(ang)) * 8f), 2f)
                                 * Mathf.Clamp01(1f - Mathf.Abs(r - mid) / (half * 4f));
                    float a = Mathf.Clamp01(band * band + glow + rune * 0.9f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }
    }

    /// <summary>
    /// Boss event (the handoff's "fortune event" state machine, made for Galaxy Raid):
    /// normal -> entrance -> event -> exit -> normal, driven by any boss on the table.
    /// Entrance: gold flash and a name banner. Event: turning golden sun-rays behind the boss and a gold glow around
    /// the screen edge. Exit: both fade out when the boss leaves or is caught. Visual only: no change to spawns or payouts.
    /// </summary>
    public class BossEvent : MonoBehaviour
    {
        public enum State { Normal, Entrance, Event, Exit }
        public static State Current { get; private set; } = State.Normal;

        public static float EntranceSeconds = 1.0f, ExitSeconds = 1.2f;

        private FishCreature _boss;
        private Image _edge;
        private float _level;          // 0..1 strength of the event look
        private Transform _rays;
        private static Sprite _raySprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Object.FindAnyObjectByType<PlayerCannon>() == null) return;
            new GameObject("BossEvent").AddComponent<BossEvent>();
        }

        private void Awake() => BuildEdge();

        private void Update()
        {
            if (!LayerStyle.Enabled) return;
            if (_boss == null || _boss.IsDead || !_boss.isActiveAndEnabled) _boss = FindBoss();

            bool want = _boss != null;
            switch (Current)
            {
                case State.Normal:
                    if (want) { Current = State.Entrance; OnEntrance(); }
                    break;
                case State.Entrance:
                    _level = Mathf.MoveTowards(_level, 1f, Time.deltaTime / EntranceSeconds);
                    if (_level >= 1f) Current = State.Event;
                    if (!want) Current = State.Exit;
                    break;
                case State.Event:
                    if (!want) Current = State.Exit;
                    break;
                case State.Exit:
                    _level = Mathf.MoveTowards(_level, 0f, Time.deltaTime / ExitSeconds);
                    if (want) Current = State.Entrance;
                    else if (_level <= 0f) Current = State.Normal;
                    break;
            }

            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 2.5f);
            if (_edge != null) { var c = _edge.color; c.a = 0.55f * _level * pulse; _edge.color = c; }
            UpdateRays();
        }

        private static FishCreature FindBoss()
        {
            foreach (var f in FishCreature.Active)
                if (f != null && !f.IsDead && f.IsBoss) return f;
            return null;
        }

        private void OnEntrance()
        {
            ArcadeFx.GoldScreenFlash(0.5f);
            if (_boss != null && _boss.Def != null)
                RaidBanner.Show(_boss.Def.Name.ToUpperInvariant() + " APPEARS!", new Color(1f, 0.82f, 0.3f), 2f);
        }

        // golden sun-rays turning slowly behind the boss (layer 2, behind the character)
        private void UpdateRays()
        {
            var cam = Camera.main;
            if (_level <= 0.001f || _boss == null || cam == null)
            {
                if (_rays != null) _rays.gameObject.SetActive(false);
                return;
            }
            if (_rays == null)
            {
                if (_raySprite == null) _raySprite = RaySprite();
                var go = new GameObject("BossRays");
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _raySprite;
                sr.sortingOrder = -9;
                _rays = go.transform;
            }
            _rays.gameObject.SetActive(true);
            _rays.position = _boss.transform.position + cam.transform.forward * 2.5f;
            _rays.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, Time.time * 12f);
            _rays.localScale = Vector3.one * Mathf.Max(8f, _boss.Radius * 4.5f);
            var r = _rays.GetComponent<SpriteRenderer>();
            r.color = new Color(1f, 0.8f, 0.35f, 0.45f * _level);
        }

        private static Sprite RaySprite()
        {
            const int n = 256, rays = 14;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u) / (Mathf.PI * 2f) * rays;
                    float beam = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(ang - Mathf.Round(ang)) * 2.4f), 1.5f);
                    float fade = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 4f);
                    float core = Mathf.Clamp01(1f - r * 2.5f) * 0.6f;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(beam * fade + core) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        // gold glow around the screen edge (layer 3), under the HUD
        private void BuildEdge()
        {
            var cgo = new GameObject("BossEventEdge", typeof(Canvas), typeof(CanvasScaler));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var img = new GameObject("Edge", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(cgo.transform, false);
            var rt = (RectTransform)img.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.raycastTarget = false;
            const int w = 256, h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Min(x, w - 1 - x) / (w * 0.5f), dy = Mathf.Min(y, h - 1 - y) / (h * 0.5f);
                    float d = Mathf.Min(dx, dy);                       // 0 at the edge, 1 in the middle
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d / 0.28f), 2.2f);
                    px[y * w + x] = new Color32(255, 196, 70, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            img.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            img.color = new Color(1f, 1f, 1f, 0f);
            _edge = img;
        }
    }
}
