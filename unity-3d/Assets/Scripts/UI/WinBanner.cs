using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Full-screen win banners (art in Assets/Resources/Effects/WinBanners).
// Tiers come from the win multiple (win / bet). Boss kills count as at least Jackpot.
public static class WinBanner
{
    public const int None = -1, Small = 0, Medium = 1, Big = 2, Mega = 3, Jackpot = 4, HugeJackpot = 5;

    static readonly string[] TierArt = { null, null, "Big_Win", "Mega_Win", "Jackpot", "Big_Win_HD" };

    public static int TierFor(long win, long bet, bool boss)
    {
        if (win <= 0) return None;
        float m = win / (float)Mathf.Max(1L, bet);
        int tier = m >= 300f ? HugeJackpot : m >= 150f ? Jackpot : m >= 50f ? Mega : m >= 20f ? Big : m >= 5f ? Medium : Small;
        if (boss && tier < Jackpot) tier = Jackpot;
        return tier;
    }

    public static void ShowTier(int tier)
    {
        if (tier < Big || tier >= TierArt.Length) return;
        Show(TierArt[tier], tier >= Mega ? 2.8f : 2.2f);
    }

    public static void Show(string art, float duration = 2f, float sizeMul = 1f, float maxAlpha = 1f)
    {
        if (string.IsNullOrEmpty(art)) return;
        Host.Get().Play(art, duration, sizeMul, maxAlpha);
    }

    class Host : MonoBehaviour
    {
        static Host _instance;
        readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
        Image _image;
        RectTransform _rect;
        Coroutine _run;

        public static Host Get()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("WinBannerHost");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<Host>();
            _instance.Build();
            return _instance;
        }

        void Build()
        {
            var canvasGo = new GameObject("WinBannerCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 950;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var imgGo = new GameObject("Banner", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(canvasGo.transform, false);
            _rect = imgGo.GetComponent<RectTransform>();
            _rect.anchorMin = _rect.anchorMax = new Vector2(0.5f, 0.5f);
            _rect.sizeDelta = new Vector2(1300, 900);
            _image = imgGo.GetComponent<Image>();
            _image.preserveAspect = true;
            _image.raycastTarget = false;
            _image.enabled = false;
        }

        Sprite Load(string art)
        {
            if (_sprites.TryGetValue(art, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Effects/WinBanners/" + art);
            s = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)) : null;
            _sprites[art] = s;
            return s;
        }

        public void Play(string art, float duration, float sizeMul = 1f, float maxAlpha = 1f)
        {
            var sprite = Load(art);
            if (sprite == null) return;
            if (_run != null) StopCoroutine(_run);
            _run = StartCoroutine(Run(sprite, duration, sizeMul, maxAlpha));
        }

        // Slams in from big, settles with a small bounce, holds, then fades out.
        IEnumerator Run(Sprite sprite, float duration, float sizeMul = 1f, float maxAlpha = 1f)
        {
            _image.sprite = sprite;
            _image.enabled = true;
            float t = 0f;
            const float slam = 0.28f;
            const float fade = 0.5f;
            while (t < duration)
            {
                float scale;
                if (t < slam)
                {
                    float k = t / slam;
                    scale = Mathf.Lerp(2.4f, 0.92f, k * k);
                }
                else
                {
                    float k = Mathf.Clamp01((t - slam) / 0.2f);
                    scale = Mathf.Lerp(0.92f, 1f, Mathf.Sin(k * Mathf.PI * 0.5f));
                }
                float alpha = t > duration - fade ? Mathf.Clamp01((duration - t) / fade) : 1f;
                _rect.localScale = Vector3.one * scale * sizeMul;
                _image.color = new Color(1f, 1f, 1f, alpha * maxAlpha);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            _image.enabled = false;
            _run = null;
        }
    }
}
