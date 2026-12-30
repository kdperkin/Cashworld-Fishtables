using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FishShooter.Audio;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// The jackpot page: a full-screen pop-up with the astronaut floating and turning in a shower of 3D gold coins,
    /// the jackpot name and the amount counting up. Tap to continue (it also closes by itself).
    /// A picture only: it shows a win that was already decided and paid elsewhere, and never pays anything itself.
    /// Self-contained: builds its own canvas and a small off-screen stage that is filmed onto the page.
    /// </summary>
    public class JackpotPopup : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        private const float CountSeconds = 1.6f, MinOpenSeconds = 1.0f, AutoCloseSeconds = 8f;
        private const int CoinCount = 22;
        private static readonly Vector3 StagePos = new Vector3(0f, -2000f, 0f);   // far below the table, out of the game camera's view

        private static JackpotPopup _instance;

        private GameObject _canvasGo, _stage;
        private RectTransform _glow, _scene;
        private TextMeshProUGUI _title, _amount, _hint;
        private RenderTexture _rt;
        private Transform _pivot, _model;
        private Transform[] _coins;
        private float[] _coinSpeed;
        private Vector3[] _coinSpin;
        private long _cents;
        private float _openedAt;

        /// <summary>Open the jackpot page. title e.g. "GRAND JACKPOT"; cents = the amount won.</summary>
        public static void Show(string title, long cents)
        {
            if (cents <= 0) return;
            if (_instance == null)
            {
                var go = new GameObject("JackpotPopup");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<JackpotPopup>();
                _instance.Build();
            }
            _instance.Open(title, cents);
        }

        // ---------------- Build ----------------

        private void Build()
        {
            // --- the page ---
            _canvasGo = new GameObject("JackpotCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasGo.transform.SetParent(transform, false);
            var canvas = _canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 950;   // above the game and banners, below the add-funds panel
            var scaler = _canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)_canvasGo.transform;

            // dark backdrop: swallows taps so nothing fires behind the page, and a tap closes it
            var dim = NewRect(root, "Dim");
            Stretch(dim);
            var dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.02f, 0.01f, 0.06f, 0.86f);
            var btn = dim.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(TapClose);

            // gold glow behind the astronaut
            _glow = NewRect(dim, "Glow");
            _glow.anchorMin = _glow.anchorMax = new Vector2(0.5f, 0.5f);
            _glow.anchoredPosition = new Vector2(0f, 30f);
            _glow.sizeDelta = new Vector2(1100f, 1100f);
            var glowTex = ArcadeFx.Radial(128, new Color(1f, 0.82f, 0.3f, 0.75f), new Color(1f, 0.5f, 0.05f, 0f), 1.5f);
            var glowImg = _glow.gameObject.AddComponent<Image>();
            glowImg.sprite = Sprite.Create(glowTex, new Rect(0, 0, glowTex.width, glowTex.height), new Vector2(0.5f, 0.5f), glowTex.width);
            glowImg.raycastTarget = false;

            // the filmed 3D scene
            _rt = new RenderTexture(1024, 1024, 16, RenderTextureFormat.ARGB32) { name = "JackpotScene" };
            _scene = NewRect(dim, "Scene");
            _scene.anchorMin = _scene.anchorMax = new Vector2(0.5f, 0.5f);
            _scene.anchoredPosition = new Vector2(0f, 30f);
            _scene.sizeDelta = new Vector2(820f, 820f);
            var raw = _scene.gameObject.AddComponent<RawImage>();
            raw.texture = _rt;
            raw.raycastTarget = false;

            _title = Text(dim, "Title", 120f, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(1700f, 160f));
            _amount = Text(dim, "Amount", 150f, new Vector2(0.5f, 0f), new Vector2(0f, 210f), new Vector2(1700f, 190f));
            _hint = Text(dim, "Hint", 40f, new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(1200f, 60f));
            CasinoText.Apply(_hint, "TAP TO CONTINUE", CasinoText.Style.Info);

            // --- the stage: astronaut, coins, a camera and a light, far away from the table ---
            _stage = new GameObject("JackpotStage");
            _stage.transform.SetParent(transform, false);
            _stage.transform.position = StagePos;

            var camGo = new GameObject("JackpotCamera");
            camGo.transform.SetParent(_stage.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -9f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 40f;
            cam.allowHDR = false;
            cam.depth = -20;
            cam.targetTexture = _rt;

            var lightGo = new GameObject("JackpotLight");
            lightGo.transform.SetParent(_stage.transform, false);
            lightGo.transform.localPosition = new Vector3(2.5f, 3f, -5f);
            var lamp = lightGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 40f;
            lamp.intensity = 4f;
            lamp.color = new Color(1f, 0.93f, 0.78f);

            _pivot = new GameObject("AstronautPivot").transform;
            _pivot.SetParent(_stage.transform, false);
            BuildAstronaut();
            BuildCoins();

            _canvasGo.SetActive(false);
            _stage.SetActive(false);
        }

        /// <summary>A copy of the astronaut character used as a prop: no game scripts run on it and it cannot be shot.</summary>
        private void BuildAstronaut()
        {
            var prefab = FishSpawner.Instance != null ? FishSpawner.Instance.PrefabFor("Astronaut") : null;
            if (prefab == null) { Debug.LogWarning("[JackpotPopup] Astronaut prefab not found in the spawner roster; the page shows coins only."); return; }

            // Built under a switched-off holder, so none of the character's scripts wake up before they are turned off.
            var holder = new GameObject("AstronautHolder");
            holder.SetActive(false);
            holder.transform.SetParent(_pivot, false);
            var model = Instantiate(prefab, holder.transform);
            model.name = "JackpotAstronaut";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            foreach (var b in model.GetComponentsInChildren<MonoBehaviour>(true)) if (b != null) b.enabled = false;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t != null && t.name == "ValueTag") t.gameObject.SetActive(false);
            holder.SetActive(true);
            _model = model.transform;

            // size it to fill the picture and centre it on the pivot
            if (TryBounds(model, out var b0))
            {
                float k = 3.4f / Mathf.Max(0.01f, Mathf.Max(b0.size.x, b0.size.y));
                _model.localScale *= k;
                if (TryBounds(model, out var b1)) _model.position += _pivot.position - b1.center;
            }
        }

        private static bool TryBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r == null || r is ParticleSystemRenderer || !r.enabled) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            return any;
        }

        private void BuildCoins()
        {
            _coins = new Transform[CoinCount];
            _coinSpeed = new float[CoinCount];
            _coinSpin = new Vector3[CoinCount];
            for (int i = 0; i < CoinCount; i++)
            {
                var go = new GameObject("JackpotCoin");
                go.transform.SetParent(_stage.transform, false);
                go.transform.localScale = new Vector3(0.5f, 0.045f, 0.5f);
                go.AddComponent<MeshFilter>().sharedMesh = GalaxyFx.CoinMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = GalaxyFx.CoinMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _coins[i] = go.transform;
                ResetCoin(i, true);
            }
        }

        private void ResetCoin(int i, bool anywhere)
        {
            // coins fall around the astronaut, in front and behind, never straight through the middle
            float x = Random.Range(1.3f, 3.6f) * (Random.value < 0.5f ? -1f : 1f);
            _coins[i].localPosition = new Vector3(x, anywhere ? Random.Range(-3.5f, 3.5f) : Random.Range(3.4f, 4.6f), Random.Range(-1.5f, 2.5f));
            _coins[i].localRotation = Random.rotation;
            _coinSpeed[i] = Random.Range(2.2f, 4.2f);
            _coinSpin[i] = new Vector3(Random.Range(200f, 520f), Random.Range(-120f, 120f), Random.Range(120f, 360f));
        }

        // ---------------- Open / close ----------------

        private void Open(string title, long cents)
        {
            if (IsOpen) { _cents += cents; return; }   // a second jackpot while the page is up adds to the amount
            _cents = cents;
            _openedAt = Time.unscaledTime;
            CasinoText.Apply(_title, string.IsNullOrEmpty(title) ? "JACKPOT" : title, CasinoText.Style.Title);
            CasinoText.Apply(_amount, GalaxyRaidRules.Money(0), CasinoText.Style.Win);
            _canvasGo.SetActive(true);
            _stage.SetActive(true);
            IsOpen = true;

            SoundManager.Instance?.PlayJackpot();
            SoundManager.Instance?.PlayAnnouncer();
            ArcadeFx.GoldScreenFlash(1f);
        }

        private void TapClose()
        {
            if (IsOpen && Time.unscaledTime - _openedAt >= MinOpenSeconds) Close();
        }

        private void Close()
        {
            IsOpen = false;
            if (_canvasGo != null) _canvasGo.SetActive(false);
            if (_stage != null) _stage.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen) return;
            float t = Time.unscaledTime - _openedAt;
            float dt = Time.unscaledDeltaTime;

            // amount counts up, then holds
            float k = Mathf.Clamp01(t / CountSeconds);
            long shown = (long)(_cents * (1f - (1f - k) * (1f - k)));
            _amount.text = GalaxyRaidRules.Money(k >= 1f ? _cents : shown);
            _amount.rectTransform.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(t * 6f));
            _title.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, Mathf.Clamp01(t / 0.35f));
            _hint.alpha = t < MinOpenSeconds ? 0f : 0.55f + 0.45f * Mathf.Sin(t * 4f);
            _glow.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(t * 2.4f));
            _glow.localRotation = Quaternion.Euler(0f, 0f, t * 20f);

            // astronaut: pops in, then floats and turns
            float pop = Mathf.Clamp01(t / 0.45f);
            float ease = 1f + 0.25f * Mathf.Sin(pop * Mathf.PI) * (1f - pop);   // a small overshoot on the way in
            _pivot.localScale = Vector3.one * Mathf.Max(0.001f, pop * ease);
            _pivot.localPosition = new Vector3(0f, Mathf.Sin(t * 1.6f) * 0.22f, 0f);
            _pivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f) * 6f, t * 45f, Mathf.Sin(t * 0.9f) * 5f);

            // coins rain and tumble
            for (int i = 0; i < _coins.Length; i++)
            {
                var c = _coins[i];
                c.localPosition += Vector3.down * _coinSpeed[i] * dt;
                c.Rotate(_coinSpin[i] * dt, Space.Self);
                if (c.localPosition.y < -4.2f) ResetCoin(i, false);
            }

            if (t >= AutoCloseSeconds) Close();
        }

        private void OnDestroy()
        {
            if (_instance == this) { _instance = null; IsOpen = false; }
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
        }

        // ---------------- UI helpers ----------------

        private static RectTransform NewRect(RectTransform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, float size, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var rt = NewRect(parent, name);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.alignment = TextAlignmentOptions.Center;
            t.fontSize = size;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }
    }
}
