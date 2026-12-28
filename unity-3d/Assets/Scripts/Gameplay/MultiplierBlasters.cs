using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FishShooter.Audio;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Two extra blasters in the bottom corners, flanking the main cannon. Tap one to bet at that multiplier
    /// (x2 / x3): every shot then costs and pays that many times the bet, so the odds stay fair. Tap it again
    /// (or pick the other) to change; the main cannon in the middle is x1.
    /// Self-contained: builds its own on-screen blasters, no scene setup needed.
    /// </summary>
    public class MultiplierBlasters : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Resources.Load<Sprite>("HUD/Cannon_Body") == null) return;   // no cannon art -> skip
            if (FindAnyObjectByType<PlayerCannon>() == null) return;
            if (FindAnyObjectByType<MultiplierBlasters>() != null) return;
            new GameObject("MultiplierBlasters").AddComponent<MultiplierBlasters>();
        }

        private Image _left, _right;
        private readonly System.Collections.Generic.Dictionary<int, Image> _barrels = new System.Collections.Generic.Dictionary<int, Image>();
        private int _active = 1;

        private void Start()
        {
            GameManager.ShotMultiplier = 1;
            Build();
        }

        private void OnDestroy()
        {
            GameManager.ShotMultiplier = 1;
        }

        private void Build()
        {
            var canvasGo = new GameObject("MultBlasterCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(canvasGo);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;   // over the ends of the HUD console (40), below pop-ups (50)
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // One at each bottom corner, the same size and look as the middle SPACE BLASTER.
            _left = MakeBlaster(canvasGo.transform, "x2", 2, new Vector2(0f, 0f), new Vector2(30f, 18f));
            _right = MakeBlaster(canvasGo.transform, "x3", 3, new Vector2(1f, 0f), new Vector2(-30f, 18f));
            Refresh();
        }

        // Body 392x252 and barrel 272x214 share one scale, like CannonSkin draws the middle cannon.
        const float BodyW = 330f;
        static float Scale => BodyW / 392f;

        private Image MakeBlaster(Transform parent, string label, int mult, Vector2 anchor, Vector2 pos)
        {
            float bodyH = 252f * Scale;
            var go = new GameObject("Blaster_" + label, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(anchor.x, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(BodyW, bodyH);

            // barrel first so it sits behind the body, pointing straight up out of it
            var barrelGo = new GameObject("Barrel", typeof(RectTransform), typeof(Image));
            var brt = barrelGo.GetComponent<RectTransform>();
            brt.SetParent(rt, false);
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.sizeDelta = new Vector2(272f * Scale, 214f * Scale);
            brt.anchoredPosition = new Vector2(0f, -0.12f * bodyH);
            var barrel = barrelGo.GetComponent<Image>();
            barrel.sprite = Resources.Load<Sprite>("HUD/Cannon_Barrel");
            barrel.raycastTarget = false;

            var bodyGo = new GameObject("Body", typeof(RectTransform), typeof(Image), typeof(Button));
            var bort = bodyGo.GetComponent<RectTransform>();
            bort.SetParent(rt, false);
            bort.anchorMin = Vector2.zero; bort.anchorMax = Vector2.one;
            bort.offsetMin = bort.offsetMax = Vector2.zero;
            var body = bodyGo.GetComponent<Image>();
            body.sprite = Resources.Load<Sprite>("HUD/Cannon_Body");
            body.raycastTarget = true;

            // multiplier label above the barrel, so the CASHWORLD plate stays visible like the middle cannon
            var tGo = new GameObject("Label", typeof(RectTransform));
            var trt = tGo.GetComponent<RectTransform>();
            trt.SetParent(rt, false);
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 0f);
            trt.anchoredPosition = new Vector2(0f, 214f * Scale - 0.12f * bodyH + 4f);
            trt.sizeDelta = new Vector2(200f, 70f);
            var tmp = tGo.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 48f;
            tmp.raycastTarget = false;
            CasinoText.Apply(tmp, label, CasinoText.Style.Win, new Color(1f, 0.9f, 0.35f));

            bodyGo.GetComponent<Button>().onClick.AddListener(() => Toggle(mult));
            _barrels[mult] = barrel;
            return body;
        }

        private void Toggle(int mult)
        {
            _active = (_active == mult) ? 1 : mult;
            GameManager.ShotMultiplier = _active;
            SoundManager.Instance?.PlayBetChange();
            if (_active != 1) WinBanner.Show("Multiplier", 0.9f, 0.45f, 0.6f);
            Refresh();
        }

        private void Refresh()
        {
            SetGlow(_left, _active == 2);
            SetGlow(_right, _active == 3);
        }

        private void SetGlow(Image img, bool on)
        {
            if (img == null) return;
            var c = on ? Color.white : new Color(0.72f, 0.74f, 0.85f, 1f);
            img.color = c;
            var root = img.rectTransform.parent as RectTransform;
            if (root != null)
            {
                root.localScale = Vector3.one * (on ? 1.08f : 1f);
                var b = root.Find("Barrel")?.GetComponent<Image>();
                if (b != null) b.color = c;
            }
        }
    }
}
