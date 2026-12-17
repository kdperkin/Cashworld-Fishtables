using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Big on-screen titles for features ("SUPERNOVA BOMB", "WIN 91,000", boss warnings) and bonus timers.
    /// Builds its own overlay canvas the first time it is used.
    /// </summary>
    public class RaidBanner : MonoBehaviour
    {
        private static RaidBanner _instance;

        private Canvas _canvas;
        private TextMeshProUGUI _title, _sub, _timer, _warning;
        private Coroutine _titleRoutine, _subRoutine, _warnRoutine;

        public static RaidBanner Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("RaidBanner_Canvas");
                    _instance = go.AddComponent<RaidBanner>();
                    _instance.Build();
                }
                return _instance;
            }
        }

        public static Transform CanvasRoot => Instance._canvas.transform;

        private void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            _title = MakeText("Title", new Vector2(0, 60), 120, new Vector2(1800, 200));
            _sub = MakeText("Sub", new Vector2(0, -80), 84, new Vector2(1600, 140));
            _timer = MakeText("Timer", new Vector2(0, 470), 56, new Vector2(1200, 90));
            _warning = MakeText("Warning", new Vector2(0, 360), 60, new Vector2(1600, 100));
            _title.gameObject.SetActive(false);
            _sub.gameObject.SetActive(false);
            _timer.gameObject.SetActive(false);
            _warning.gameObject.SetActive(false);
        }

        private TextMeshProUGUI MakeText(string name, Vector2 pos, float size, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = box;
            rt.anchoredPosition = pos;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.alignment = TextAlignmentOptions.Center;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.raycastTarget = false;
            t.outlineWidth = 0.25f;
            t.outlineColor = new Color32(20, 0, 40, 255);
            if (CashWorldLetters.Asset != null) t.spriteAsset = CashWorldLetters.Asset;   // CashWorld lettering
            t.enableAutoSizing = true;            // long lines shrink to fit the banner instead of spilling off screen
            t.fontSizeMax = size;
            t.fontSizeMin = size * 0.4f;
            t.enableWordWrapping = false;
            return t;
        }

        // ---------------- Public API ----------------

        public static void Show(string text, Color color, float duration = 1.8f)
        {
            var b = Instance;
            if (b._titleRoutine != null) b.StopCoroutine(b._titleRoutine);
            b._titleRoutine = b.StartCoroutine(b.Pop(b._title, text, color, duration));
        }

        public static void ShowWin(string label, long amount, Color color, float duration = 2.6f)
        {
            var b = Instance;
            if (b._subRoutine != null) b.StopCoroutine(b._subRoutine);
            string money = FishShooter.Gameplay.GalaxyRaidRules.Money(amount);
            string txt = string.IsNullOrEmpty(label) ? $"WIN {money}" : $"{label}  WIN {money}";
            b._subRoutine = b.StartCoroutine(b.Pop(b._sub, txt, color, duration));
        }

        public static void Warn(string text, Color color, float duration = 2.5f)
        {
            var b = Instance;
            if (b._warnRoutine != null) b.StopCoroutine(b._warnRoutine);
            b._warnRoutine = b.StartCoroutine(b.Blink(b._warning, text, color, duration));
        }

        public static void SetTimer(string text, Color color)
        {
            var b = Instance;
            b._timer.gameObject.SetActive(true);
            CashWorldLetters.Apply(b._timer, text);
            b._timer.color = color;
        }

        public static void ClearTimer()
        {
            if (_instance != null) _instance._timer.gameObject.SetActive(false);
        }

        // ---------------- Animation ----------------

        private IEnumerator Pop(TextMeshProUGUI t, string text, Color color, float duration)
        {
            t.gameObject.SetActive(true);
            CashWorldLetters.Apply(t, text);
            float time = 0f;
            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                float inT = Mathf.Clamp01(time / 0.25f);
                float scale = inT < 1f ? Mathf.LerpUnclamped(0.2f, 1f, EaseOutBack(inT)) : 1f + Mathf.Sin(time * 8f) * 0.02f;
                t.rectTransform.localScale = Vector3.one * scale;
                float fade = 1f - Mathf.Clamp01((time - (duration - 0.35f)) / 0.35f);
                var c = color; c.a = fade;
                t.color = c;
                yield return null;
            }
            t.gameObject.SetActive(false);
        }

        private IEnumerator Blink(TextMeshProUGUI t, string text, Color color, float duration)
        {
            t.gameObject.SetActive(true);
            CashWorldLetters.Apply(t, text);
            float time = 0f;
            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                var c = color; c.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(time * 6f));
                t.color = c;
                yield return null;
            }
            t.gameObject.SetActive(false);
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }

    /// <summary>
    /// Jackpot Roulette bonus: three spinning rings, tap to stop. The inner ring pays the most (up to x800).
    /// </summary>
    public class JackpotRouletteUI : MonoBehaviour
    {
        private static Sprite _disc;

        private int _bet;
        private Action<long> _onDone;
        private RectTransform[] _rings;
        private float[] _speed;
        private int _ring, _index;
        private bool _stopping;

        public static void Run(int bet, Action<long> onDone)
        {
            var go = new GameObject("JackpotRoulette", typeof(RectTransform));
            go.transform.SetParent(RaidBanner.CanvasRoot, false);
            var ui = go.AddComponent<JackpotRouletteUI>();
            ui._bet = bet;
            ui._onDone = onDone;
            ui.Build();
        }

        private void Build()
        {
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(700, 700);
            rt.anchoredPosition = new Vector2(0, -20);

            // Decide the result first (weighted by ring), then spin to land on it.
            float r = UnityEngine.Random.value;
            var chance = GalaxyRaidRules.RouletteRingChance;
            _ring = r < chance[0] ? 0 : (r < chance[0] + chance[1] ? 1 : 2);
            int[][] values = { GalaxyRaidRules.RouletteOuter, GalaxyRaidRules.RouletteMiddle, GalaxyRaidRules.RouletteInner };
            _index = UnityEngine.Random.Range(0, values[_ring].Length);

            Color[] colors = { new Color(0.35f, 0.1f, 0.6f, 0.95f), new Color(0.1f, 0.3f, 0.75f, 0.95f), new Color(0.85f, 0.6f, 0.1f, 0.97f) };
            float[] sizes = { 640, 450, 260 };
            float[] radii = { 270, 178, 88 };
            _rings = new RectTransform[3];
            _speed = new[] { 220f, -300f, 400f };

            for (int i = 0; i < 3; i++)
            {
                var ring = new GameObject("Ring" + i, typeof(RectTransform));
                ring.transform.SetParent(transform, false);
                var rr = (RectTransform)ring.transform;
                rr.sizeDelta = new Vector2(sizes[i], sizes[i]);
                var img = ring.AddComponent<Image>();
                img.sprite = Disc();
                img.color = colors[i];
                img.raycastTarget = false;
                _rings[i] = rr;

                int n = values[i].Length;
                for (int k = 0; k < n; k++)
                {
                    float a = k * 360f / n * Mathf.Deg2Rad;
                    var lbl = new GameObject("x" + values[i][k], typeof(RectTransform));
                    lbl.transform.SetParent(ring.transform, false);
                    var lr = (RectTransform)lbl.transform;
                    lr.sizeDelta = new Vector2(150, 60);
                    lr.anchoredPosition = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * radii[i];
                    lr.localRotation = Quaternion.Euler(0, 0, -k * 360f / n);
                    var t = lbl.AddComponent<TextMeshProUGUI>();
                    CashWorldLetters.Apply(t, "x" + values[i][k]);
                    t.alignment = TextAlignmentOptions.Center;
                    t.fontSize = i == 2 ? 40 : 34;
                    t.fontStyle = FontStyles.Bold;
                    t.color = i == 2 ? new Color(0.3f, 0.1f, 0f) : Color.white;
                    t.raycastTarget = false;
                }
            }

            // Pointer at the top
            var ptr = new GameObject("Pointer", typeof(RectTransform));
            ptr.transform.SetParent(transform, false);
            var pr = (RectTransform)ptr.transform;
            pr.sizeDelta = new Vector2(46, 46);
            pr.anchoredPosition = new Vector2(0, 345);
            pr.localRotation = Quaternion.Euler(0, 0, 45);
            var pimg = ptr.AddComponent<Image>();
            pimg.color = new Color(1f, 0.25f, 0.2f);
            pimg.raycastTarget = false;

            GameManager.InputBlocked = true;
            RaidBanner.Show("JACKPOT ROULETTE", new Color(1f, 0.85f, 0.2f), 2.2f);
            RaidBanner.SetTimer("TAP TO STOP  -  MAX x800", new Color(1f, 0.9f, 0.4f));
            StartCoroutine(SpinRoutine());
        }

        private IEnumerator SpinRoutine()
        {
            float t = 0f;
            yield return null; // ignore the tap that caught the crab
            while (t < 6f)
            {
                t += Time.deltaTime;
                for (int i = 0; i < 3; i++) _rings[i].localRotation *= Quaternion.Euler(0, 0, _speed[i] * Time.deltaTime);
                var p = Pointer.current;
                if (t > 0.4f && p != null && p.press.wasPressedThisFrame) break;
                yield return null;
            }

            // Ease every ring to a stop; the chosen ring lands its prize under the pointer.
            int[][] values = { GalaxyRaidRules.RouletteOuter, GalaxyRaidRules.RouletteMiddle, GalaxyRaidRules.RouletteInner };
            float[] from = new float[3], to = new float[3];
            for (int i = 0; i < 3; i++)
            {
                from[i] = _rings[i].localEulerAngles.z;
                int n = values[i].Length;
                int k = i == _ring ? _index : UnityEngine.Random.Range(0, n);
                float target = k * 360f / n;
                float dir = Mathf.Sign(_speed[i]);
                float delta = Mathf.Repeat((target - from[i]) * dir, 360f) + 360f;
                to[i] = from[i] + delta * dir;
            }
            float d = 1.8f, e = 0f;
            while (e < d)
            {
                e += Time.deltaTime;
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(e / d), 3f);
                for (int i = 0; i < 3; i++) _rings[i].localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(from[i], to[i], k));
                yield return null;
            }

            int mult = values[_ring][_index];
            long win = (long)mult * _bet;
            RaidBanner.ClearTimer();
            RaidBanner.Show("x" + mult, new Color(1f, 0.85f, 0.2f), 2.2f);
            for (int i = 0; i < 3; i++) _rings[i].GetComponent<Image>().color *= i == _ring ? 1.25f : 0.45f;
            GalaxyFx.Shake(0.25f, 0.4f);
            yield return new WaitForSeconds(1.2f);
            RaidBanner.ShowWin("JACKPOT ROULETTE", win, new Color(1f, 0.85f, 0.2f));
            _onDone?.Invoke(win);
            yield return new WaitForSeconds(1.2f);
            GameManager.InputBlocked = false;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            GameManager.InputBlocked = false;
        }

        private static Sprite Disc()
        {
            if (_disc != null) return _disc;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((1f - d) * 60f);
                    float rim = d > 0.94f ? 1.3f : 1f;
                    tex.SetPixel(x, y, new Color(rim, rim, rim, a));
                }
            tex.Apply();
            _disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
            return _disc;
        }
    }
}
