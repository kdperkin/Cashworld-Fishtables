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
            canvas.sortingOrder = 20;   // below the gold/blue HUD panel (40) and pop-ups (50) so it never covers them
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // Anchored to the bottom-centre and flanking the middle cannon, so they sit fully on-screen
            // in the open gaps (not jammed into the corners where they clipped).
            _left = MakeBlaster(canvasGo.transform, "x2", 2, new Vector2(0.5f, 0f), new Vector2(-480f, 40f));
            _right = MakeBlaster(canvasGo.transform, "x3", 3, new Vector2(0.5f, 0f), new Vector2(480f, 40f));
            Refresh();
        }

        private Image MakeBlaster(Transform parent, string label, int mult, Vector2 anchor, Vector2 pos)
        {
            var go = new GameObject("Blaster_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0f);   // anchor by the base so the whole blaster sits above the screen edge
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(300f, 360f);

            var body = go.GetComponent<Image>();
            body.sprite = Resources.Load<Sprite>("HUD/Cannon_Body");
            body.preserveAspect = true;
            body.raycastTarget = true;

            // barrel pointing up out of the body
            var barrelGo = new GameObject("Barrel", typeof(RectTransform), typeof(Image));
            var brt = barrelGo.GetComponent<RectTransform>();
            brt.SetParent(rt, false);
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(0f, -55f);
            brt.sizeDelta = new Vector2(110f, 165f);
            var barrel = barrelGo.GetComponent<Image>();
            barrel.sprite = Resources.Load<Sprite>("HUD/Cannon_Barrel");
            barrel.preserveAspect = true;
            barrel.raycastTarget = false;

            // multiplier label
            var tGo = new GameObject("Label", typeof(RectTransform));
            var trt = tGo.GetComponent<RectTransform>();
            trt.SetParent(rt, false);
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(0f, -8f);
            trt.sizeDelta = new Vector2(240f, 110f);
            var tmp = tGo.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 62f;
            tmp.raycastTarget = false;
            CasinoText.Apply(tmp, label, CasinoText.Style.Win, new Color(1f, 0.9f, 0.35f));

            go.GetComponent<Button>().onClick.AddListener(() => Toggle(mult));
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
            img.color = on ? Color.white : new Color(0.72f, 0.74f, 0.85f, 0.85f);
            img.rectTransform.localScale = Vector3.one * (on ? 1.12f : 1f);
        }
    }
}
