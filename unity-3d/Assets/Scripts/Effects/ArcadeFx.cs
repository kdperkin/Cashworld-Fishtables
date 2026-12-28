using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Screen-level arcade effects (reference video 2): a full-screen gold coin flash for big wins,
    /// a sea-foam frame that closes in around the screen during a bonus, and a big ribbon banner slam.
    /// Everything is drawn from textures made in code, so no art files are needed. Cosmetic only.
    /// </summary>
    public static class ArcadeFx
    {
        /// <summary>Full-screen gold glow with drifting coin sparkles. About 1.4 seconds.</summary>
        public static void GoldScreenFlash(float strength = 1f) => Host.Get().Flash(strength);

        /// <summary>Sea-foam frame around the screen edges, on or off (fades).</summary>
        public static void Frame(bool on) => Host.Get().SetFrame(on);

        /// <summary>Ribbon banner with a title, a multiplier and a total, slammed across the screen.</summary>
        public static void BannerSlam(string title, string multiplier, string total, float seconds = 3f) =>
            Host.Get().Banner(title, multiplier, total, seconds);

        // ---------------- textures made in code ----------------

        internal static Texture2D Radial(int size, Color inner, Color outer, float power = 1.6f)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Clamp01(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c);
                    px[y * size + x] = Color.Lerp(inner, outer, Mathf.Pow(d, power));
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        // white-blue foam that is thick at the edges and clear in the middle, with a cloudy rim
        static Texture2D Foam(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1), v = y / (float)(h - 1);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u) * (w / (float)h), Mathf.Min(v, 1f - v));   // distance to nearest edge
                    float n = Mathf.PerlinNoise(u * 9f, v * 6f) * 0.6f + Mathf.PerlinNoise(u * 23f, v * 17f) * 0.4f;
                    float a = Mathf.Clamp01((0.16f + n * 0.12f - edge) / 0.07f);
                    var col = Color.Lerp(new Color(0.72f, 0.86f, 1f), Color.white, n);
                    px[y * w + x] = new Color(col.r, col.g, col.b, a * 0.92f);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static Sprite ToSprite(Texture2D t) => Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));

        class Host : MonoBehaviour
        {
            static Host _instance;
            RectTransform _root;
            Image _glow, _frame;
            Sprite _coin;
            Coroutine _frameRun;

            public static Host Get()
            {
                if (_instance != null) return _instance;
                var go = new GameObject("ArcadeFxHost");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<Host>();
                _instance.Build();
                return _instance;
            }

            void Build()
            {
                var canvasGo = new GameObject("ArcadeFxCanvas", typeof(Canvas), typeof(CanvasScaler));
                canvasGo.transform.SetParent(transform, false);
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 900;   // over the HUD, under the win banners (950)
                var scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;
                _root = (RectTransform)canvasGo.transform;

                _frame = Full("SeaFoamFrame", ToSprite(Foam(384, 216)));
                _frame.color = new Color(1, 1, 1, 0);
                _glow = Full("GoldGlow", ToSprite(Radial(128, new Color(1f, 0.85f, 0.35f, 0.85f), new Color(1f, 0.6f, 0.1f, 0.35f), 1.2f)));
                _glow.color = new Color(1, 1, 1, 0);
                _coin = ToSprite(Radial(32, new Color(1f, 0.95f, 0.6f, 1f), new Color(1f, 0.75f, 0.2f, 0f), 2.2f));
            }

            Image Full(string name, Sprite s)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(_root, false);
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var img = go.GetComponent<Image>();
                img.sprite = s;
                img.raycastTarget = false;
                return img;
            }

            public void Flash(float strength) => StartCoroutine(FlashRun(Mathf.Clamp01(strength)));

            IEnumerator FlashRun(float strength)
            {
                // bokeh coins drifting up through the glow
                int n = Mathf.RoundToInt(28 * strength) + 8;
                for (int i = 0; i < n; i++) StartCoroutine(Bokeh());
                const float life = 1.4f;
                for (float t = 0; t < life; t += Time.unscaledDeltaTime)
                {
                    float a = t < 0.15f ? t / 0.15f : 1f - (t - 0.15f) / (life - 0.15f);
                    _glow.color = new Color(1, 1, 1, Mathf.Clamp01(a) * 0.75f * strength);
                    yield return null;
                }
                _glow.color = new Color(1, 1, 1, 0);
            }

            IEnumerator Bokeh()
            {
                var go = new GameObject("Coin", typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(_root, false);
                rt.anchorMin = rt.anchorMax = new Vector2(Random.value, Random.Range(-0.05f, 0.7f));
                float size = Random.Range(30f, 110f);
                rt.sizeDelta = new Vector2(size, size);
                var img = go.GetComponent<Image>();
                img.sprite = _coin;
                img.raycastTarget = false;
                float life = Random.Range(0.9f, 1.6f), rise = Random.Range(80f, 260f), delay = Random.Range(0f, 0.3f);
                yield return new WaitForSecondsRealtime(delay);
                for (float t = 0; t < life; t += Time.unscaledDeltaTime)
                {
                    float k = t / life;
                    rt.anchoredPosition = new Vector2(Mathf.Sin(k * 6f + size) * 12f, k * rise);
                    img.color = new Color(1, 1, 1, Mathf.Sin(k * Mathf.PI));
                    yield return null;
                }
                Destroy(go);
            }

            public void SetFrame(bool on)
            {
                if (_frameRun != null) StopCoroutine(_frameRun);
                _frameRun = StartCoroutine(FrameRun(on ? 1f : 0f));
            }

            IEnumerator FrameRun(float target)
            {
                float start = _frame.color.a;
                for (float t = 0; t < 0.5f; t += Time.unscaledDeltaTime)
                {
                    float a = Mathf.Lerp(start, target, t / 0.5f);
                    _frame.color = new Color(1, 1, 1, a);
                    _frame.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, a);   // closes in from outside
                    yield return null;
                }
                _frame.color = new Color(1, 1, 1, target);
                _frame.rectTransform.localScale = Vector3.one;
            }

            public void Banner(string title, string multiplier, string total, float seconds) =>
                StartCoroutine(BannerRun(title, multiplier, total, seconds));

            IEnumerator BannerRun(string title, string multiplier, string total, float seconds)
            {
                var go = new GameObject("BannerSlam", typeof(RectTransform));
                var rt = (RectTransform)go.transform;
                rt.SetParent(_root, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.52f);
                rt.sizeDelta = new Vector2(2300f, 330f);
                rt.localRotation = Quaternion.Euler(0, 0, 6f);

                // red ribbon with a gold edge
                var edge = new GameObject("Edge", typeof(RectTransform), typeof(Image));
                var ert = (RectTransform)edge.transform; ert.SetParent(rt, false);
                ert.anchorMin = Vector2.zero; ert.anchorMax = Vector2.one; ert.offsetMin = new Vector2(0, -10); ert.offsetMax = new Vector2(0, 10);
                edge.GetComponent<Image>().color = new Color(1f, 0.78f, 0.25f);
                var ribbon = new GameObject("Ribbon", typeof(RectTransform), typeof(Image));
                var rrt = (RectTransform)ribbon.transform; rrt.SetParent(rt, false);
                rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
                ribbon.GetComponent<Image>().color = new Color(0.7f, 0.08f, 0.1f);

                Text(rt, title, 150f, new Vector2(0, 55f), CasinoText.Style.Title, new Color(1f, 0.85f, 0.3f));
                Text(rt, multiplier, 96f, new Vector2(-260f, -95f), CasinoText.Style.Win, new Color(1f, 0.95f, 0.6f));
                Text(rt, total, 96f, new Vector2(260f, -95f), CasinoText.Style.Win, new Color(1f, 0.95f, 0.6f));

                for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
                {
                    float s = t < 0.28f ? Mathf.Lerp(2.6f, 0.94f, (t / 0.28f) * (t / 0.28f))
                                        : Mathf.Lerp(0.94f, 1f, Mathf.Sin(Mathf.Clamp01((t - 0.28f) / 0.2f) * Mathf.PI * 0.5f));
                    rt.localScale = Vector3.one * s;
                    float a = t > seconds - 0.5f ? (seconds - t) / 0.5f : 1f;
                    foreach (var g in go.GetComponentsInChildren<Graphic>()) { var c = g.color; c.a = a; g.color = c; }
                    yield return null;
                }
                Destroy(go);
            }

            static void Text(RectTransform parent, string s, float size, Vector2 pos, CasinoText.Style style, Color tint)
            {
                var go = new GameObject("Text", typeof(RectTransform));
                var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = pos;
                rt.sizeDelta = new Vector2(2000f, size * 1.4f);
                var tmp = go.AddComponent<TextMeshProUGUI>();
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = size;
                tmp.raycastTarget = false;
                CasinoText.Apply(tmp, s, style, tint);
            }
        }
    }
}
