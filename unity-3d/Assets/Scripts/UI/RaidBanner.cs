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
        private TextMeshProUGUI _title, _sub, _timer, _timerDetail, _warning;
        private RectTransform _timerPanel;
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

            // big pop-ups (CashWorld alphabet, larger now that the letters are 3D)
            _title = MakeText("Title", new Vector2(0, 70), 150, new Vector2(1850, 230));
            _sub = MakeText("Sub", new Vector2(0, -95), 104, new Vector2(1700, 170));
            _warning = MakeText("Warning", new Vector2(0, 360), 76, new Vector2(1700, 120));

            // bonus panel at the bottom, between the bet box and the TAP TO SHOOT line:
            // the bonus name in the alphabet on top, its countdown and winnings in green below
            _timerPanel = BuildTimerPanel();
            _timer = MakeText("Timer", new Vector2(0, 22), 40, new Vector2(270, 60), _timerPanel);
            _timerDetail = MakeText("TimerDetail", new Vector2(0, -26), 28, new Vector2(270, 40), _timerPanel);
            _title.gameObject.SetActive(false);
            _sub.gameObject.SetActive(false);
            _warning.gameObject.SetActive(false);
            _timerPanel.gameObject.SetActive(false);
        }

        private RectTransform BuildTimerPanel()
        {
            var go = new GameObject("BonusPanel", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.253f, 0f);   // between the bet box and TAP TO SHOOT
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(290, 112);
            rt.anchoredPosition = new Vector2(0, 14);
            var img = go.AddComponent<Image>();
            img.sprite = PanelSprite();
            img.type = Image.Type.Sliced;
            img.color = new Color(0.05f, 0.03f, 0.14f, 0.78f);
            img.raycastTarget = false;
            var edge = go.AddComponent<Outline>();
            edge.effectColor = new Color(1f, 0.78f, 0.2f, 0.9f);   // thin gold trim
            edge.effectDistance = new Vector2(2f, -2f);
            return rt;
        }

        private static Sprite _panelSprite;
        private static Sprite PanelSprite()
        {
            if (_panelSprite != null) return _panelSprite;
            const int S = 64, R = 22;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(R - x, x - (S - 1 - R)));
                    float dy = Mathf.Max(0, Mathf.Max(R - y, y - (S - 1 - R)));
                    float a = Mathf.Clamp01(R + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            _panelSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(R, R, R, R));
            return _panelSprite;
        }

        private TextMeshProUGUI MakeText(string name, Vector2 pos, float size, Vector2 box, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent != null ? parent : transform, false);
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
            t.enableAutoSizing = true;            // long lines shrink to fit the banner instead of spilling off screen
            t.fontSizeMax = size;
            t.fontSizeMin = size * 0.18f;          // long messages shrink to fit the screen
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        // ---------------- Public API ----------------

        public static void Show(string text, Color color, float duration = 1.8f)
        {
            var b = Instance;
            if (b._titleRoutine != null) b.StopCoroutine(b._titleRoutine);
            b._titleRoutine = b.StartCoroutine(b.Pop(b._title, text, CasinoText.Style.Title, color, duration));
        }

        public static void ShowWin(string label, long amount, Color color, float duration = 2.6f)
        {
            var b = Instance;
            if (b._subRoutine != null) b.StopCoroutine(b._subRoutine);
            string money = FishShooter.Gameplay.GalaxyRaidRules.Money(amount);
            string txt = string.IsNullOrEmpty(label) ? $"WIN {money}" : $"{label}  WIN {money}";
            b._subRoutine = b.StartCoroutine(b.Pop(b._sub, txt, CasinoText.Style.Win, color, duration));
        }

        public static void Warn(string text, Color color, float duration = 2.5f)
        {
            var b = Instance;
            if (b._warnRoutine != null) b.StopCoroutine(b._warnRoutine);
            b._warnRoutine = b.StartCoroutine(b.Blink(b._warning, text, color, duration));
        }

        /// <summary>Moves the bonus panel onto another canvas (the CashWorld dashboard docks it above the console).</summary>
        public static void DockBonusPanel(RectTransform parent, Vector2 anchor, Vector2 position, float scale = 1f)
        {
            var b = Instance;
            b._timerPanel.SetParent(parent, false);
            b._timerPanel.anchorMin = b._timerPanel.anchorMax = anchor;
            b._timerPanel.pivot = new Vector2(0.5f, 0f);
            b._timerPanel.anchoredPosition = position;
            b._timerPanel.localScale = Vector3.one * scale;
        }

        public static void SetTimer(string text, Color color)
        {
            var b = Instance;
            b._timerPanel.gameObject.SetActive(true);
            // "FREE SPINS  12s  FREE SHOTS x2   $5.00" -> name on top, the rest underneath
            string name = text ?? "", detail = "";
            int cut = name.IndexOf("  ");
            if (cut < 0) cut = name.IndexOf(" - ");
            if (cut > 0) { detail = name.Substring(cut).Trim().Trim('-').Trim(); name = name.Substring(0, cut).Trim(); }
            while (detail.Contains("   ")) detail = detail.Replace("   ", "  ");
            CasinoText.ApplyAlphabet(b._timer, name, CasinoText.Style.Timer, 4f);
            CasinoText.Apply(b._timerDetail, detail.Replace("  ", "  •  "), CasinoText.Style.Timer);
            b._timerDetail.gameObject.SetActive(detail.Length > 0);
            b._timer.rectTransform.anchoredPosition = new Vector2(0, detail.Length > 0 ? 22 : 0);
        }

        public static void ClearTimer()
        {
            if (_instance != null) _instance._timerPanel.gameObject.SetActive(false);
        }

        // ---------------- Animation ----------------

        private IEnumerator Pop(TextMeshProUGUI t, string text, CasinoText.Style style, Color color, float duration)
        {
            t.gameObject.SetActive(true);
            CasinoText.ApplyAlphabet(t, text, style);
            float time = 0f;
            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                float inT = Mathf.Clamp01(time / 0.25f);
                float scale = inT < 1f ? Mathf.LerpUnclamped(0.2f, 1f, EaseOutBack(inT)) : 1f + Mathf.Sin(time * 8f) * 0.02f;
                t.rectTransform.localScale = Vector3.one * scale;
                float fade = 1f - Mathf.Clamp01((time - (duration - 0.35f)) / 0.35f);
                t.color = new Color(1f, 1f, 1f, fade);   // the style's own colours, faded
                yield return null;
            }
            t.gameObject.SetActive(false);
        }

        private IEnumerator Blink(TextMeshProUGUI t, string text, Color color, float duration)
        {
            t.gameObject.SetActive(true);
            CasinoText.ApplyAlphabet(t, text, CasinoText.Style.Warning);
            float time = 0f;
            while (time < duration)
            {
                time += Time.unscaledDeltaTime;
                t.color = new Color(1f, 1f, 1f, 0.75f + 0.25f * Mathf.Abs(Mathf.Sin(time * 6f)));   // blinks but stays readable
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
                    CasinoText.Apply(t, "x" + values[i][k], i == 2 ? CasinoText.Style.Win : CasinoText.Style.Button);
                    t.alignment = TextAlignmentOptions.Center;
                    t.fontSize = i == 2 ? 42 : 36;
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
