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
        private static MultiplierBlasters _instance;
        private int _nextCorner;

        /// <summary>
        /// The corner cannons join in: one of them (alternating) fires its own lightning at the same target,
        /// with a muzzle flash and a quick recoil. Visual only; the shot is the main cannon's.
        /// </summary>
        public static void FireAlong(Vector3 target)
        {
            if (_instance == null || _instance._left == null || _instance._right == null) return;
            var img = (_instance._nextCorner++ & 1) == 0 ? _instance._left : _instance._right;
            var root = img.rectTransform.parent as RectTransform;
            var barrel = root != null ? root.Find("Barrel") as RectTransform : null;
            var tip = barrel != null ? barrel : img.rectTransform;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 screen = RectTransformUtility.WorldToScreenPoint(null, tip.TransformPoint(new Vector3(0f, tip.rect.yMax, 0f)));
            Vector3 from = GalaxyFx.ViewportToLane(screen.x / Screen.width, screen.y / Screen.height);
            ImpactFx.Lightning(from, target);
            _instance.StartCoroutine(_instance.Recoil(root));
        }

        private System.Collections.IEnumerator Recoil(RectTransform root)
        {
            if (root == null) yield break;
            Vector2 home = new Vector2(root.anchoredPosition.x, _seatY);   // always settle back on the seat, even if the bar moved mid-recoil
            for (float t = 0; t < 0.12f; t += Time.unscaledDeltaTime)
            {
                root.anchoredPosition = home + Vector2.down * 14f * (1f - t / 0.12f);
                yield return null;
            }
            root.anchoredPosition = home;
        }

        private void Start()
        {
            _instance = this;
            GameManager.ShotMultiplier = 1;
            Build();
        }

        private void OnDestroy()
        {
            GameManager.ShotMultiplier = 1;
        }

        // ---------- Seating on the bottom bar ----------
        // The cannons sit just above the top edge of the bottom bar (the HUD console), so they never cover it.
        // The bar's height changes with the screen shape, so its top edge is measured, not assumed.
        private Canvas _canvas;
        private RectTransform _console;
        private readonly Vector3[] _corners = new Vector3[4];
        private float _seatY = 18f;

        /// <summary>Height of the bottom bar's top edge, in this canvas's units (1920x1080 reference). 0 until it is known.</summary>
        public static float BarTop { get; private set; }

        private void LateUpdate()
        {
            if (_left == null || _right == null || _canvas == null) return;
            if (_console == null)
            {
                var dash = FishShooter.UI.CashWorldDashboard.Instance;
                if (dash == null || dash.Root == null) return;
                foreach (var rt in dash.Root.GetComponentsInChildren<RectTransform>(true))
                    if (rt.name == "Console") { _console = rt; break; }
                if (_console == null) return;
            }
            _console.GetWorldCorners(_corners);                                  // overlay canvas: these are screen pixels
            float top = _corners[1].y / Mathf.Max(0.01f, _canvas.scaleFactor);   // into this canvas's units
            if (top <= 0f || Mathf.Abs(top + 6f - _seatY) < 0.5f) return;
            BarTop = top;
            _seatY = top + 6f;
            Seat(_left); Seat(_right);
        }

        private void Seat(Image body)
        {
            var root = body.rectTransform.parent as RectTransform;
            if (root != null) root.anchoredPosition = new Vector2(root.anchoredPosition.x, _seatY);
        }

        private void Build()
        {
            var canvasGo = new GameObject("MultBlasterCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(canvasGo);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;   // above the HUD console (40), below pop-ups (50)
            _canvas = canvas;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // One at each bottom corner, seated on top of the bottom bar (see LateUpdate), never over it.
            _left = MakeBlaster(canvasGo.transform, "x2", 2, new Vector2(0f, 0f), new Vector2(30f, _seatY));
            _right = MakeBlaster(canvasGo.transform, "x3", 3, new Vector2(1f, 0f), new Vector2(-30f, _seatY));
            Refresh();
        }

        // Body 392x252 and barrel 272x214 share one scale, like CannonSkin draws the middle cannon.
        const float BodyW = 250f;   // smaller than the middle cannon, so the corners of the table stay clear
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
            brt.anchoredPosition = new Vector2(0f, -0.38f * bodyH);   // most of the barrel tucked behind the body, like the middle cannon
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
            trt.anchoredPosition = new Vector2(0f, 214f * Scale - 0.38f * bodyH + 4f);
            trt.sizeDelta = new Vector2(200f, 70f);
            var tmp = tGo.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 48f;
            tmp.raycastTarget = false;
            CasinoText.Apply(tmp, label, CasinoText.Style.Win, new Color(1f, 0.9f, 0.35f));

            bodyGo.GetComponent<Button>().onClick.AddListener(() => Toggle(mult));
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
