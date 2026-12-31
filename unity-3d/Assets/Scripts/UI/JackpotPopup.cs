using System.Collections.Generic;
using FishShooter.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// The jackpot show: a full-screen Vegas-style scene. One of three plays, in turn:
    ///   0 Cosmic Cash        - the astronaut blasts up through a star vortex and throws cash with both hands
    ///   1 Poseidon's Treasure - Poseidon rises out of a gold pile and slams; coins erupt on both sides
    ///   2 Lucky Sevens       - slot reels spin and lock on 7 7 7, then the star of the show jumps out in front
    /// The letters slam in one at a time, the amount climbs with every throw and slams home, chasing bulbs run round
    /// the screen, slot-machine sounds play underneath, and the announcer calls the jackpot.
    /// Tap once to jump to the full amount, again to continue. It also closes by itself.
    /// A picture only: it shows a win that was already decided and paid elsewhere, and never pays anything itself.
    /// </summary>
    public class JackpotPopup : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public const int SceneCount = 3;

        private const int Throws = 6, BillCount = 54, CoinCount = 64;
        private const float ThrowEvery = 0.62f, HoldSeconds = 4.2f, CamDistance = 11f, Fov = 34f;
        private static readonly Vector3 StagePos = new Vector3(0f, -2000f, 0f);   // far below the table, out of the game camera's view

        private class SceneDef
        {
            public string[] Cast;               // character ids; the first one found is used
            public Color Inner, Outer, RayA, RayB, Rim;
            public float Boom;                  // the moment the star appears
            public float Height, Y, Yaw;
        }

        private static readonly SceneDef[] Defs =
        {
            new SceneDef { Cast = new[] { "Astronaut" }, Boom = 1.0f, Height = 4.0f, Y = -0.25f, Yaw = 90f,
                Inner = new Color(0.42f, 0.16f, 0.85f), Outer = new Color(0.03f, 0.01f, 0.14f), RayA = new Color(0.45f, 0.75f, 1f, 0.55f), RayB = new Color(1f, 0.35f, 0.95f, 0.4f), Rim = new Color(0.4f, 0.7f, 1f) },
            new SceneDef { Cast = new[] { "NeptunesGoldenDominion", "EmperorStarCrab" }, Boom = 1.1f, Height = 4.4f, Y = -0.25f, Yaw = 180f,
                Inner = new Color(0.05f, 0.55f, 0.62f), Outer = new Color(0.0f, 0.05f, 0.16f), RayA = new Color(1f, 0.85f, 0.35f, 0.6f), RayB = new Color(0.35f, 1f, 0.9f, 0.35f), Rim = new Color(1f, 0.75f, 0.25f) },
            new SceneDef { Cast = new[] { "RegalTideOtter", "NeonTreasureMermaid" }, Boom = 2.15f, Height = 3.5f, Y = -1.05f, Yaw = 205f,
                Inner = new Color(0.85f, 0.10f, 0.28f), Outer = new Color(0.16f, 0.0f, 0.08f), RayA = new Color(1f, 0.8f, 0.3f, 0.55f), RayB = new Color(1f, 0.35f, 0.5f, 0.4f), Rim = new Color(1f, 0.4f, 0.7f) },
        };

        private class Money { public Transform T; public GameObject Go; public Vector3 V, Spin; public bool Bill, On; public float Seed; }
        private class Letter { public TextMeshProUGUI T; public Image Art; public RectTransform Rt; public float X, W, DY, Punch; public char C; }
        private class Pop { public TextMeshProUGUI T; public float Age = 9f; public Vector2 From, To; }

        private static JackpotPopup _instance;
        private static int _next = -1;
        private static readonly Dictionary<string, Material> MoneyMats = new Dictionary<string, Material>();
        private static Mesh _billMesh, _coinMesh;

        private GameObject _canvasGo, _stage;
        private RectTransform _root, _shaker;
        private CanvasGroup _group;
        private RawImage _film;
        private Image _flash;
        private RenderTexture _rt;
        private Camera _cam;
        private Light _key, _rimA, _rimB;
        private SpriteRenderer _bg, _raysA, _raysB, _fx, _burst;
        private readonly SpriteRenderer[] _beams = new SpriteRenderer[4];
        private readonly Transform[] _actors = new Transform[SceneCount];
        private readonly Transform[] _props = new Transform[SceneCount];
        private readonly Material[] _reels = new Material[3];
        private readonly Money[] _money = new Money[BillCount + CoinCount];
        private readonly List<Letter> _title = new List<Letter>(), _amount = new List<Letter>();
        private readonly Pop[] _pops = new Pop[Throws];
        private readonly List<Image> _bulbs = new List<Image>();
        private readonly Image[] _sparkles = new Image[10];
        private TextMeshProUGUI _hint;
        private AudioSource _one, _reelLoop, _coinLoop;

        private int _scene, _thrown, _bulbStep, _reelsStopped;
        private long _cents, _shown, _from, _to;
        private float _t, _moveAt, _final, _shake, _rain, _throwPunch, _slam;
        private float _throwSide = 1f;
        private bool _boomed, _ended, _closing;
        private float _closeT;
        private string _titleText;
        private Camera _tableCam;
        private int _tableMask;

        /// <summary>Open the show with the next scene. title e.g. "GRAND JACKPOT"; cents = the amount won.</summary>
        public static void Show(string title, long cents)
        {
            if (cents <= 0) return;
            if (IsOpen && _instance != null && !_instance._closing) { _instance.AddMore(cents); return; }   // a second jackpot adds to the amount
            _next = _next < 0 ? Random.Range(0, SceneCount) : (_next + 1) % SceneCount;
            ShowScene(_next, title, cents);
        }

        /// <summary>Open the show with a chosen scene (0, 1 or 2).</summary>
        public static void ShowScene(int scene, string title, long cents)
        {
            if (cents <= 0) return;
            if (_instance == null)
            {
                var go = new GameObject("JackpotPopup");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<JackpotPopup>();
                _instance.Build();
            }
            if (IsOpen) _instance.Close();
            _next = Mathf.Clamp(scene, 0, SceneCount - 1);
            _instance.Open(_next, title, cents);
        }

        // ==================================================================== build

        private void Build()
        {
            _one = Source(false, 1f); _reelLoop = Source(true, 0f); _coinLoop = Source(true, 0f);

            _canvasGo = new GameObject("JackpotCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            _canvasGo.transform.SetParent(transform, false);
            var canvas = _canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 970;   // above everything, the add-funds button included
            var scaler = _canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            _group = _canvasGo.GetComponent<CanvasGroup>();
            _root = (RectTransform)_canvasGo.transform;

            // black behind everything: swallows taps so nothing fires behind the show
            var back = Img(_root, "Back", null, Color.black);
            Stretch(back.rectTransform);
            back.raycastTarget = true;
            var btn = back.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(Tap);

            _shaker = NewRect(_root, "Shaker");
            Stretch(_shaker);
            var film = NewRect(_shaker, "Film");
            Stretch(film);
            film.offsetMin = new Vector2(-30, -30); film.offsetMax = new Vector2(30, 30);   // room to shake without showing an edge
            _film = film.gameObject.AddComponent<RawImage>();
            _film.raycastTarget = false;

            var bulb = Art("Bulb");
            for (int i = 0; i < 56; i++)
            {
                var b = Img(_root, "Bulb", bulb, Color.white);
                b.rectTransform.sizeDelta = new Vector2(54, 54);
                _bulbs.Add(b);
            }
            var spark = Art("Sparkle");
            for (int i = 0; i < _sparkles.Length; i++) _sparkles[i] = Img(_shaker, "Sparkle", spark, Color.white);

            for (int i = 0; i < _pops.Length; i++)
            {
                _pops[i] = new Pop { T = Label(_shaker, "Pop", 120f) };
                CasinoText.Dress(_pops[i].T, CasinoText.Style.Win);
                _pops[i].T.alpha = 0f;
            }
            _hint = Label(_root, "Hint", 38f);
            _hint.rectTransform.anchorMin = _hint.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _hint.rectTransform.anchoredPosition = new Vector2(0f, 78f);
            CasinoText.Apply(_hint, "TAP TO CONTINUE", CasinoText.Style.Info);

            _flash = Img(_root, "Flash", null, new Color(1, 1, 1, 0));
            Stretch(_flash.rectTransform);

            BuildStage();
            _canvasGo.SetActive(false);
            _stage.SetActive(false);
        }

        private void BuildStage()
        {
            _stage = new GameObject("JackpotStage");
            _stage.transform.SetParent(transform, false);
            _stage.transform.position = StagePos;
            var s = _stage.transform;

            _cam = new GameObject("JackpotCamera").AddComponent<Camera>();
            _cam.transform.SetParent(s, false);
            _cam.transform.localPosition = new Vector3(0f, 0f, -CamDistance);
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.fieldOfView = Fov;
            _cam.nearClipPlane = 0.2f; _cam.farClipPlane = 40f;
            _cam.allowHDR = false;
            _cam.depth = -20;

            _key = Lamp(s, new Vector3(2.5f, 3.5f, -6f), new Color(1f, 0.95f, 0.85f), 2.2f);
            _rimA = Lamp(s, new Vector3(-4.5f, 1.5f, 1.2f), Color.white, 2.2f);
            _rimB = Lamp(s, new Vector3(4.5f, 1.5f, 1.2f), Color.white, 2.2f);

            _bg = Flat(s, "Backdrop", null, 6f, -50);
            var rays = Art("Rays");
            _raysA = Flat(s, "RaysA", rays, 5.2f, -40);
            _raysB = Flat(s, "RaysB", rays, 5f, -39);
            _fx = Flat(s, "Effect", null, 4f, -30);
            var beam = Art("Beam");
            for (int i = 0; i < _beams.Length; i++) _beams[i] = Flat(s, "Beam", beam, 3.5f, -20);
            _burst = Flat(s, "Burst", null, 1.6f, -5);

            // the stars and their props
            for (int i = 0; i < SceneCount; i++)
            {
                _actors[i] = new GameObject("Actor" + i).transform;
                _actors[i].SetParent(s, false);
                Cast(_actors[i], Defs[i]);
                _props[i] = new GameObject("Props" + i).transform;
                _props[i].SetParent(s, false);
            }
            BuildPile(_props[1]);
            BuildReels(_props[2]);

            // the money, reused for the whole show
            var bill = MoneyMat("Bill", 0.25f); var coin = MoneyMat("Coin", 0.6f);
            for (int i = 0; i < _money.Length; i++)
            {
                bool isBill = i < BillCount;
                var go = Prop(s, isBill ? "Bill" : "Coin", isBill ? BillMesh : CoinMesh, isBill ? bill : coin);
                go.transform.localScale = Vector3.one * (isBill ? 1.15f : 0.62f);
                go.SetActive(false);
                _money[i] = new Money { T = go.transform, Go = go, Bill = isBill };
            }
        }

        /// <summary>A copy of a character used as a prop: no game scripts run on it and it cannot be shot.</summary>
        private static void Cast(Transform pivot, SceneDef d)
        {
            GameObject prefab = null;
            foreach (var id in d.Cast)
            {
                prefab = FishSpawner.Instance != null ? FishSpawner.Instance.PrefabFor(id) : null;
                if (prefab != null) break;
            }
            if (prefab == null) { Debug.LogWarning("[JackpotPopup] no model for " + string.Join("/", d.Cast)); return; }

            // Built under a switched-off holder, so none of the character's scripts wake up before they are turned off.
            var holder = new GameObject("Holder");
            holder.SetActive(false);
            holder.transform.SetParent(pivot, false);
            var model = Instantiate(prefab, holder.transform);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            foreach (var b in model.GetComponentsInChildren<MonoBehaviour>(true)) if (b != null) b.enabled = false;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) if (c != null) c.enabled = false;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t != null && t.name == "ValueTag") t.gameObject.SetActive(false);
            holder.SetActive(true);

            if (TryBounds(model, out var b0))
            {
                model.transform.localScale *= d.Height / Mathf.Max(0.01f, Mathf.Max(b0.size.y, Mathf.Max(b0.size.x, b0.size.z) * 0.72f));
                if (TryBounds(model, out var b1)) model.transform.position += pivot.position - b1.center;
            }
        }

        private static bool TryBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r == null || r is ParticleSystemRenderer || r is SpriteRenderer || !r.enabled) continue;
                if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
            }
            return any;
        }

        private static void BuildPile(Transform parent)
        {
            // a hill of coins across the bottom, made into one mesh so it costs one draw
            var parts = new List<CombineInstance>();
            var rng = new System.Random(77);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int i = 0; i < 260; i++)
            {
                float x = R(-6.5f, 6.5f), hill = 1.5f * Mathf.Exp(-x * x / 7f) + 0.35f;
                var pos = new Vector3(x, -3.55f + hill * R(0.55f, 1f), R(-1.4f, 1.2f));
                var rot = Quaternion.Euler(R(40f, 110f), R(-50f, 50f), R(0f, 360f));
                parts.Add(new CombineInstance { mesh = CoinMesh, transform = Matrix4x4.TRS(pos, rot, Vector3.one * R(0.65f, 0.95f)) });
            }
            var m = new Mesh { name = "CoinPile", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.CombineMeshes(parts.ToArray(), true, true);
            Prop(parent, "CoinPile", m, MoneyMat("Coin", 0.6f));
        }

        private void BuildReels(Transform parent)
        {
            var gold = PictureMat(null, 0f);
            gold.SetColor("_BaseColor", new Color(0.95f, 0.50f, 0.06f)); gold.SetColor("_EmissionColor", new Color(0.30f, 0.13f, 0.01f)); gold.SetFloat("_Smoothness", 0.7f);
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 2.12f;
                _reels[i] = PictureMat("Reel", 0.92f);
                if (_reels[i].GetTexture("_BaseMap") != null) _reels[i].GetTexture("_BaseMap").wrapMode = TextureWrapMode.Repeat;   // the strip goes round and round
                _reels[i].SetTextureScale("_BaseMap", new Vector2(1f, 0.34f));
                var q = Prop(parent, "Reel", CasinoFx.Quad, _reels[i]);
                q.transform.localPosition = new Vector3(x, 0f, 0f);
                q.transform.localScale = new Vector3(1.95f, 2.65f, 1f);
                var shade = Flat(parent, "Shade", Art("ReelShade"), -0.02f, -3);
                shade.transform.localPosition = new Vector3(x, 0f, -0.02f);
                Fit(shade, 1.95f, 2.65f);
            }
            for (int i = 0; i < 4; i++) Bar(parent, gold, new Vector3((i - 1.5f) * 2.12f, 0f, -0.05f), new Vector3(0.2f, 3.0f, 0.25f));
            Bar(parent, gold, new Vector3(0f, 1.42f, -0.05f), new Vector3(6.56f, 0.24f, 0.3f));
            Bar(parent, gold, new Vector3(0f, -1.42f, -0.05f), new Vector3(6.56f, 0.24f, 0.3f));
        }

        private static void Bar(Transform parent, Material mat, Vector3 pos, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Frame";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ==================================================================== open / close

        private void Open(int scene, string title, long cents)
        {
            _scene = scene; _cents = cents; _shown = _from = _to = 0;
            _t = _closeT = _shake = _throwPunch = _slam = _rain = 0f;
            _thrown = _reelsStopped = 0; _bulbStep = -1; _final = float.MaxValue; _moveAt = -9f;
            _boomed = _ended = _closing = false;
            _titleText = string.IsNullOrEmpty(title) ? "JACKPOT" : title.ToUpperInvariant();
            var d = Defs[scene];

            float aspect = Mathf.Clamp(Screen.width / (float)Mathf.Max(1, Screen.height), 0.45f, 2.4f);
            int h = Mathf.Clamp(Screen.height, 480, 900), w = Mathf.RoundToInt(h * aspect);
            if (_rt == null || _rt.width != w || _rt.height != h)
            {
                if (_rt != null) { _cam.targetTexture = null; _rt.Release(); Destroy(_rt); }
                _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "JackpotScene", antiAliasing = 1 };   // 1: the web build draws with one sample, and 2 breaks every frame there
            }
            _cam.targetTexture = _rt; _film.texture = _rt;
            // on a tall phone the camera steps back so the star still fits across
            _cam.transform.localPosition = new Vector3(0f, 0f, -CamDistance * Mathf.Max(1f, 1.25f / aspect));

            Set(_bg, ToSprite(ArcadeFx.Radial(128, d.Inner, d.Outer, 0.8f))); Fit(_bg, 34f, 22f);
            _raysA.color = d.RayA; _raysB.color = d.RayB; Fit(_raysA, 24f, 24f); Fit(_raysB, 19f, 19f);
            _rimA.color = _rimB.color = d.Rim;
            Set(_fx, scene == 0 ? Fx("FX_Neon_Vortex_of_Stars") : null);
            Set(_burst, Fx(scene == 0 ? "FX_Jackpot_Burst" : "FX_Cash_Blast"));
            _burst.color = Color.clear;
            for (int i = 0; i < SceneCount; i++) { _actors[i].gameObject.SetActive(i == scene); _props[i].gameObject.SetActive(i == scene); _actors[i].localScale = Vector3.zero; }
            foreach (var m in _money) { m.On = false; m.Go.SetActive(false); }
            foreach (var p in _pops) { p.Age = 9f; p.T.alpha = 0f; }

            _canvasGo.SetActive(true); _stage.SetActive(true);
            _group.alpha = 1f;
            Canvas.ForceUpdateCanvases();
            PlaceBulbs();
            TitleLetters(_titleText, 250f, 0.92f);
            Letters(_amount, GalaxyRaidRules.Money(cents), 230f, 0.90f);
            SetAmount(0);
            Animate(0f);
            IsOpen = true;

            // the table behind is fully covered, so it isn't drawn while the show is on
            _tableCam = Camera.main;
            if (_tableCam != null) { _tableMask = _tableCam.cullingMask; _tableCam.cullingMask = 0; }

            MusicPlayer.Duck(0.12f, 60f);
            _flash.color = new Color(1f, 1f, 1f, 0.9f);
            Cue("SlotPack/01_Lever_Pull", 1f);
            Loop(_reelLoop, "SlotPack/03_Slot_Reels", 0.55f);
        }

        private void AddMore(long cents)
        {
            _cents += cents;
            Letters(_amount, GalaxyRaidRules.Money(_cents), 230f, 0.90f);
            if (_ended) { _ended = false; Finish(); } else SetAmount(_shown);
        }

        private void Tap()
        {
            if (!IsOpen || _closing || _t < 0.6f) return;
            if (!_ended) { if (!_boomed) Boom(); Finish(); return; }
            if (_t > _final + 0.6f) BeginClose();
        }

        private void BeginClose()
        {
            if (_closing) return;
            _closing = true; _closeT = 0f;
            ShowTable();
            MusicPlayer.Duck(1f, 0f);
        }

        private void ShowTable()
        {
            if (_tableCam != null && _tableCam.cullingMask == 0) _tableCam.cullingMask = _tableMask;
            _tableCam = null;
        }

        private void Close()
        {
            ShowTable();
            IsOpen = _closing = false;
            _one.Stop(); _reelLoop.Stop(); _coinLoop.Stop();
            MusicPlayer.Duck(1f, 0f);
            if (_canvasGo != null) _canvasGo.SetActive(false);
            if (_stage != null) _stage.SetActive(false);
        }

        private void OnDestroy()
        {
            ShowTable();
            if (_instance == this) { _instance = null; IsOpen = false; }
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
        }

        // ==================================================================== the show

        private void Update()
        {
            if (!IsOpen) return;
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
#if UNITY_EDITOR
            if (FilmStep > 0f) dt = FilmStep;
#endif
            _t += dt;
            var d = Defs[_scene];

            if (_scene == 2)
                for (int i = _reelsStopped; i < 3; i++)
                    if (_t >= ReelStop(i)) { _reelsStopped++; _shake = Mathf.Max(_shake, 10f); Cue("SlotPack/10_Metal_Clank", 1f, 0.9f + i * 0.12f); Cue("Synth/Multiplier_Ding", 0.8f, 1f + i * 0.19f); }

            if (!_boomed && _t >= d.Boom) Boom();
            if (_boomed && !_ended)
            {
                if (_thrown < Throws && _t >= d.Boom + 0.45f + _thrown * ThrowEvery) Throw();
                else if (_thrown >= Throws && _t >= d.Boom + 0.45f + Throws * ThrowEvery) Finish();
            }
            if (_ended && !_closing && _t > _final + HoldSeconds) BeginClose();

            Animate(dt);

            if (_closing)
            {
                _closeT += dt;
                _group.alpha = 1f - Mathf.Clamp01(_closeT / 0.35f);
                _reelLoop.volume = _coinLoop.volume = 0.4f * _group.alpha;
                if (_closeT >= 0.35f) Close();
            }
        }

        private static float ReelStop(int i) => 0.95f + i * 0.42f;

        /// <summary>The star appears: flash, burst, letters, chime and the announcer.</summary>
        private void Boom()
        {
            _boomed = true;
            if (_t < Defs[_scene].Boom) _t = Defs[_scene].Boom;
            _flash.color = new Color(1f, 0.95f, 0.75f, 1f);
            _shake = 34f;
            Cue("SlotPack/09_Jackpot_Chime", 0.5f);          // the effects sit under the announcer
            Cue("Treasure/Gold_Burst", 0.55f);
            Cue("SlotPack/Big_Win", 0.3f);
            Loop(_coinLoop, "SlotPack/08_Coin_Shower", 0.4f);
            _reelLoop.volume = 0.3f;
            for (int i = 0; i < 26; i++) Launch(i % 2 == 0, new Vector3(Random.Range(-1f, 1f), -0.5f, 0.6f), new Vector3(Random.Range(-6f, 6f), Random.Range(3f, 9f), Random.Range(-3.5f, 1f)));
            Say(TitleLine(_titleText), 0.4f);
        }

        private static string TitleLine(string t) =>
            t.Contains("MEGA") ? "Jackpot_Mega" : t.Contains("GRAND") ? "Jackpot_Grand" : t.Contains("MAJOR") ? "Jackpot_Major" : t.Contains("MINOR") ? "Jackpot_Minor" : "Jackpot";

        /// <summary>One throw: money flies from one side, "+$" pops out, and the amount climbs by exactly that much.</summary>
        private void Throw()
        {
            _thrown++;
            _throwSide = -_throwSide; _throwPunch = 1f;
            long goal = _thrown >= Throws ? _cents : _cents * _thrown / Throws;
            long add = goal - _to;
            _from = _shown; _to = goal; _moveAt = _t;

            var hand = new Vector3(_throwSide * 1.1f, Defs[_scene].Y + 0.7f, -0.6f);
            for (int i = 0; i < 9; i++) Launch(true, hand, new Vector3(_throwSide * Random.Range(1f, 6.5f), Random.Range(3f, 7.5f), Random.Range(-4.5f, 0.5f)));
            for (int i = 0; i < 8; i++) Launch(false, hand, new Vector3(_throwSide * Random.Range(0.5f, 6f), Random.Range(3f, 8f), Random.Range(-4f, 0.5f)));
            if (_scene == 1)
                for (int s = -1; s <= 1; s += 2)
                    for (int i = 0; i < 6; i++) Launch(false, new Vector3(s * 3.4f, -3.1f, 0.4f), new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(8.5f, 12f), Random.Range(-1.5f, 0.6f)));

            if (add > 0)
            {
                var p = _pops[(_thrown - 1) % _pops.Length];
                CasinoText.Apply(p.T, "+" + GalaxyRaidRules.Money(add), CasinoText.Style.Win);
                float half = _root.rect.width * 0.5f;
                p.From = new Vector2(_throwSide * half * 0.22f, 40f);
                p.To = new Vector2(_throwSide * half * Random.Range(0.52f, 0.66f), Random.Range(90f, 230f));
                p.Age = 0f;
            }
            _shake = Mathf.Max(_shake, _scene == 1 ? 18f : 9f);
            Cue(_thrown % 2 == 0 ? "SlotPack/07_Coins_Into_Metal_Tray" : "Treasure/Coin_Pile_Impact", 0.45f, 1f + _thrown * 0.03f);
            Cue("Synth/Multiplier_Ding", 0.3f, 0.85f + _thrown * 0.12f);   // climbs in pitch with the amount
        }

        /// <summary>The full amount slams home.</summary>
        private void Finish()
        {
            if (_ended) return;
            _ended = true; _final = _t; _thrown = Throws;
            _from = _to = _shown = _cents; SetAmount(_cents);
            foreach (var l in _amount) l.Punch = 1f;
            _slam = 1f; _shake = 40f; _throwPunch = 1f;
            _flash.color = new Color(1f, 0.86f, 0.35f, 0.95f);
            for (int i = 0; i < 44; i++) Launch(i % 2 == 0, new Vector3(Random.Range(-2.5f, 2.5f), -2.6f, 0.5f), new Vector3(Random.Range(-4f, 4f), Random.Range(6f, 12f), Random.Range(-4.5f, 0.5f)));
            Cue("SlotPack/11_Arcade_Win_Jingle", 0.5f);
            Cue("Synth/Bonus_Fanfare", 0.3f);
            Say("Winner_" + (_scene + 1), 0.7f);
        }

        // -------------------------------------------------------------------- per frame

        private void Animate(float dt)
        {
            var d = Defs[_scene];
            float a = _t - d.Boom;                                   // time since the star appeared
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 70f);
            _throwPunch = Mathf.MoveTowards(_throwPunch, 0f, dt * 2.6f);
            _slam = Mathf.MoveTowards(_slam, 0f, dt * 2.8f);
            _shaker.anchoredPosition = _shake <= 0f ? Vector2.zero : new Vector2(Mathf.Sin(_t * 91f), Mathf.Cos(_t * 77f)) * _shake * 0.7f;
            var fc = _flash.color; fc.a = Mathf.MoveTowards(fc.a, 0f, dt * 4.5f); _flash.color = fc;

            // light show
            float lit = Mathf.Clamp01(a / 0.25f);
            _raysA.transform.localRotation = Quaternion.Euler(0f, 0f, _t * 16f);
            _raysB.transform.localRotation = Quaternion.Euler(0f, 0f, -_t * 24f);
            _raysA.color = Fade(d.RayA, 0.25f + 0.75f * lit); _raysB.color = Fade(d.RayB, 0.2f + 0.8f * lit);
            for (int i = 0; i < _beams.Length; i++)
            {
                var b = _beams[i];
                float x = (i - 1.5f) * 3.4f, sway = Mathf.Sin(_t * (1.1f + i * 0.17f) + i * 1.7f) * 24f;
                b.transform.localScale = new Vector3(0.9f, 1.05f, 1f);
                b.transform.localRotation = Quaternion.Euler(0f, 0f, sway);
                b.transform.localPosition = new Vector3(x, -5.2f, 3.5f) + b.transform.localRotation * new Vector3(0f, b.sprite != null ? b.sprite.bounds.extents.y * 1.05f : 0f, 0f);
                b.color = Fade(Color.HSVToRGB(Mathf.Repeat(i * 0.21f + _t * 0.09f, 1f), 0.55f, 1f), 0.5f * lit);
            }
            if (_scene == 0)
            {
                float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / d.Boom));
                Fit(_fx, 11f * open, 9f * open);
                _fx.transform.localRotation = Quaternion.Euler(0f, 0f, -_t * (a < 0f ? 260f : 70f));
                _fx.color = new Color(1f, 1f, 1f, 0.95f);
            }
            if (a >= 0f && a < 1.1f)
            {
                float k = a / 1.1f, sz = Mathf.Lerp(3f, 11f, 1f - (1f - k) * (1f - k));
                Fit(_burst, sz, sz * 0.7f);
                _burst.transform.localPosition = new Vector3(0f, -0.3f, 1.6f);
                _burst.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1.6f - k * 1.6f));
            }
            else _burst.color = Color.clear;

            Actor(d, a);
            if (_scene == 1)
            {
                float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / 0.8f));
                _props[1].localPosition = new Vector3(0f, (up - 1f) * 3f + Mathf.Sin(_throwPunch * Mathf.PI) * 0.12f, 0f);
            }
            if (_scene == 2) Reels(a);

            // money keeps raining once the amount has landed
            if (_ended && !_closing)
            {
                _rain += dt;
                while (_rain > 0.045f)
                {
                    _rain -= 0.045f;
                    Launch(Random.value < 0.55f, new Vector3(Random.Range(-6.5f, 6.5f), 4.6f, Random.Range(-3.5f, 1.5f)), new Vector3(Random.Range(-0.6f, 0.6f), -Random.Range(1f, 3f), 0f));
                }
            }
            MoveMoney(dt);

            // words and numbers
            for (int i = 0; i < _title.Count; i++)
            {
                var l = _title[i];
                float k = (a - 0.05f - i * 0.055f) / 0.34f;
                float s = k <= 0f ? 0f : k >= 1f ? 1f : Mathf.LerpUnclamped(3.4f, 1f, Back(k));
                float wave = a > 1.4f ? Mathf.Sin(_t * 5f - i * 0.55f) : 0f;
                l.Rt.localScale = Vector3.one * Mathf.Max(0f, s * (1f + 0.05f * wave));
                l.Rt.anchoredPosition = new Vector2(l.X, -165f + l.DY + wave * 11f);
                l.Rt.localRotation = Quaternion.Euler(0f, 0f, k > 0f && k < 1f ? (1f - k) * (i % 2 == 0 ? 35f : -35f) : wave * 2.5f);
                if (l.Art != null) l.Art.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k * 3f)); else l.T.alpha = Mathf.Clamp01(k * 3f);
            }
            float mk = Mathf.Clamp01((_t - _moveAt) / (ThrowEvery * 0.8f));
            if (!_ended) SetAmount(_from + (long)((_to - _from) * (double)(1f - (1f - mk) * (1f - mk))));
            float show = Mathf.Clamp01((a - 0.3f) / 0.2f), beat = _ended ? 0.045f * Mathf.Sin(_t * 7f) : 0f;
            for (int i = 0; i < _amount.Count; i++)
            {
                var l = _amount[i];
                l.Punch = Mathf.MoveTowards(l.Punch, 0f, dt * 5f);
                float s = show * (1f + 0.28f * l.Punch + beat) * (1f + 0.9f * _slam * _slam);
                l.T.rectTransform.localScale = Vector3.one * s;
                l.T.rectTransform.anchoredPosition = new Vector2(l.X * show * (1f + 0.9f * _slam * _slam), 205f + 22f * l.Punch);
            }
            foreach (var p in _pops)
            {
                p.Age += dt;
                float k = p.Age / 1.15f;
                if (k >= 1f) { p.T.alpha = 0f; continue; }
                float e = 1f - (1f - k) * (1f - k);
                p.T.rectTransform.anchoredPosition = Vector2.Lerp(p.From, p.To, e);
                p.T.rectTransform.localScale = Vector3.one * (k < 0.22f ? Mathf.LerpUnclamped(0.2f, 1.15f, Back(k / 0.22f)) : 1.15f);
                p.T.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Sign(p.To.x) * 8f);
                p.T.alpha = k > 0.7f ? (1f - k) / 0.3f : 1f;
            }

            // sparkles and chasing bulbs
            for (int i = 0; i < _sparkles.Length; i++)
            {
                float ph = _t * 1.5f + i * 0.37f, k = Mathf.Repeat(ph, 1f);
                int turn = Mathf.FloorToInt(ph);
                float hx = Mathf.Repeat(turn * 0.618f + i * 0.131f, 1f), hy = Mathf.Repeat(turn * 0.414f + i * 0.273f, 1f);
                var rt = _sparkles[i].rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.12f + hx * 0.76f, i < 6 ? 0.78f + hy * 0.16f : 0.12f + hy * 0.16f);
                float s = Mathf.Sin(k * Mathf.PI);
                rt.sizeDelta = Vector2.one * 210f * s;
                rt.localRotation = Quaternion.Euler(0f, 0f, k * 50f);
                _sparkles[i].color = new Color(1f, 0.97f, 0.8f, a > 0.4f ? s : 0f);
            }
            if (_bulbRoom != _root.rect.size) PlaceBulbs();
            int step = Mathf.FloorToInt(_t * (_ended ? 14f : 9f));
            if (step != _bulbStep)
            {
                _bulbStep = step;
                for (int i = 0; i < _bulbs.Count; i++)
                {
                    bool on = _ended ? (i + step) % 2 == 0 : (i + step) % 4 < 2;
                    _bulbs[i].color = on ? new Color(1f, 0.93f, 0.55f, 1f) : new Color(0.75f, 0.25f, 0.1f, 0.75f);
                }
            }
            _hint.alpha = _ended && _t > _final + 1.2f ? 0.6f + 0.4f * Mathf.Sin(_t * 4f) : 0f;
        }

        /// <summary>The star's performance: a different entrance per scene, then a hop and a lean with every throw.</summary>
        private void Actor(SceneDef d, float a)
        {
            var p = _actors[_scene];
            if (a < 0f) { p.localScale = Vector3.zero; return; }
            float k = Mathf.Clamp01(a / 0.6f), e = Back(k);
            float hop = Mathf.Sin(_throwPunch * Mathf.PI), swing = _throwPunch * _throwSide;
            var pos = new Vector3(0f, d.Y + Mathf.Sin(_t * 2f) * 0.10f + hop * 0.38f, 0f);
            float yaw = d.Yaw + Mathf.Sin(_t * 1.3f) * 14f - swing * 28f, roll = -swing * 15f + Mathf.Sin(_t * 1.7f) * 3f, scale = 1f;
            switch (_scene)
            {
                case 0: pos.y += Mathf.LerpUnclamped(-6f, 0f, e); yaw += (1f - k) * 720f; scale = 0.4f + 0.6f * k; break;       // blasts up, spinning
                case 1: pos.y += Mathf.LerpUnclamped(-5f, 0f, e); yaw += (1f - k) * 60f; break;                                    // rises from the gold
                case 2: scale = Mathf.LerpUnclamped(0f, 1f, e); pos.z = Mathf.LerpUnclamped(1.5f, -0.6f, k); break;              // jumps out of the machine
            }
            p.localPosition = pos;
            p.localRotation = Quaternion.Euler(0f, yaw, roll);
            p.localScale = new Vector3(1f + hop * 0.06f, 1f - hop * 0.05f + hop * 0.1f, 1f) * Mathf.Max(0.001f, scale);
        }

        private void Reels(float a)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(a / 0.5f));
            _props[2].localPosition = new Vector3(0f, Mathf.Lerp(0f, 0.95f, k), Mathf.Lerp(0.5f, 2f, k));
            _props[2].localScale = Vector3.one * (1f + (_ended ? 0.02f * Mathf.Sin(_t * 9f) : 0f));
            for (int i = 0; i < 3; i++)
            {
                float left = ReelStop(i) - _t;
                float off = left > 0f ? left * 3.1f : Mathf.Sin(-left * 22f) * 0.022f * Mathf.Exp(left * 7f);   // spins, then a small bounce as it locks
                _reels[i].SetTextureOffset("_BaseMap", new Vector2(0f, 0.875f - 0.17f + off));
                float glow = left <= 0f && a > -0.4f ? 1.05f + 0.25f * Mathf.Sin(_t * 12f) : 0.92f;
                _reels[i].SetColor("_EmissionColor", Color.white * glow);
            }
        }

        private void Launch(bool bill, Vector3 pos, Vector3 v)
        {
            int a = bill ? 0 : BillCount, n = bill ? BillCount : _money.Length;
            for (int i = a; i < n; i++)
            {
                var m = _money[i];
                if (m.On) continue;
                m.On = true; m.V = v; m.Seed = Random.value * 9f;
                m.Spin = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * (bill ? 260f : 620f);
                m.T.localPosition = pos; m.T.localRotation = Random.rotation;
                m.Go.SetActive(true);
                return;
            }
        }

        private void MoveMoney(float dt)
        {
            float near = _cam.transform.localPosition.z + 2.2f;
            foreach (var m in _money)
            {
                if (!m.On) continue;
                m.V.y -= (m.Bill ? 7.5f : 13f) * dt;
                if (m.Bill)
                {
                    // paper: air drag, a slow fall, and a side-to-side flutter
                    float drag = Mathf.Exp(-1.5f * dt);
                    m.V.x *= drag; m.V.z *= drag; m.V.y = Mathf.Max(m.V.y, -2.6f);
                    m.V.x += Mathf.Sin(_t * 5f + m.Seed * 4f) * 5f * dt;
                }
                var p = m.T.localPosition + m.V * dt;
                m.T.localPosition = p;
                m.T.Rotate(m.Spin * dt, Space.Self);
                if (p.y < -5f || p.z < near) { m.On = false; m.Go.SetActive(false); }
            }
        }

        // ==================================================================== words

        private static readonly Dictionary<char, Sprite> LetterArt = new Dictionary<char, Sprite>();

        /// <summary>
        /// The title in the CashWorld Casino Alphabet, one picture per letter so each can slam in on its own.
        /// Cut straight from the alphabet sheet with its own spacing. A letter the alphabet lacks uses the title font.
        /// </summary>
        private void TitleLetters(string text, float size, float share)
        {
            foreach (var old in _title) Destroy(old.Rt.gameObject);
            _title.Clear();
            var sheet = CashWorldLetters.Asset;
            float px = sheet != null ? size / Mathf.Max(1f, sheet.faceInfo.pointSize) : 1f, pen = 0f;
            foreach (char c in text)
            {
                var l = new Letter { C = c };
                TMP_SpriteCharacter ch = null;
                if (sheet != null && c != ' ') foreach (var x in sheet.spriteCharacterTable) if (x != null && x.name == c.ToString()) { ch = x; break; }
                if (ch != null && ch.glyph != null && sheet.spriteSheet is Texture2D tex)
                {
                    var g = ch.glyph.glyphRect; var m = ch.glyph.metrics;
                    float cut = tex.width / 2048f;      // the positions are for the full-size sheet, whatever size this platform loads
                    if (!LetterArt.TryGetValue(c, out var sp) || sp == null)
                        LetterArt[c] = sp = Sprite.Create(tex, new Rect(g.x * cut, g.y * cut, g.width * cut, g.height * cut), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                    l.Art = Img(_shaker, "TitleLetter", sp, Color.white);
                    l.Rt = l.Art.rectTransform;
                    l.Rt.sizeDelta = new Vector2(g.width, g.height) * px;
                    l.X = pen + (m.horizontalBearingX + g.width * 0.5f) * px;
                    l.DY = (m.horizontalBearingY - g.height * 0.5f) * px - size * 0.36f;
                    l.W = m.horizontalAdvance * px;
                }
                else
                {
                    l.T = Label(_shaker, "TitleLetter", size * 0.8f);
                    CasinoText.Apply(l.T, c.ToString(), CasinoText.Style.Title);
                    l.Rt = l.T.rectTransform;
                    l.W = c == ' ' ? size * 0.32f : l.T.GetPreferredValues().x;
                    l.X = pen + l.W * 0.5f;
                }
                l.Rt.anchorMin = l.Rt.anchorMax = new Vector2(0.5f, 1f);
                pen += l.W;
                _title.Add(l);
            }
            float fit = Mathf.Min(1f, _root.rect.width * share / Mathf.Max(1f, pen));
            foreach (var l in _title)
            {
                l.X = (l.X - pen * 0.5f) * fit; l.DY *= fit;
                if (l.Art != null) l.Rt.sizeDelta *= fit; else l.T.fontSize *= fit;
            }
        }

        /// <summary>One text object per letter, laid out on a line that always fits the screen.</summary>
        private void Letters(List<Letter> list, string text, float size, float share)
        {
            while (list.Count < text.Length) list.Add(new Letter { T = Label(_shaker, "AmountDigit", size) });
            float total = 0f, digit = 0f;
            for (int i = 0; i < list.Count; i++)
            {
                var l = list[i];
                bool used = i < text.Length;
                l.T.gameObject.SetActive(used);
                if (!used) continue;
                l.T.fontSize = size; l.C = text[i]; l.Punch = 0f;
                l.T.rectTransform.anchorMin = l.T.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                string s = text[i].ToString();
                CasinoText.Apply(l.T, s, CasinoText.Style.Win);
                if (text[i] == ' ') l.W = size * 0.42f;
                else
                {
                    l.W = l.T.GetPreferredValues().x;
                    if (l.W < size * 0.1f) l.W = size * 0.6f;
                    if (char.IsDigit(text[i])) digit = Mathf.Max(digit, l.W);
                }
            }
            if (digit > 0f) for (int i = 0; i < text.Length; i++) if (char.IsDigit(text[i])) list[i].W = digit * 1.04f;   // digits never jiggle as they roll
            for (int i = 0; i < text.Length; i++) total += list[i].W;
            float fit = Mathf.Min(1f, _root.rect.width * share / Mathf.Max(1f, total)), x = -total * fit * 0.5f;
            for (int i = 0; i < text.Length; i++)
            {
                list[i].T.fontSize = size * fit;
                list[i].X = x + list[i].W * fit * 0.5f;
                x += list[i].W * fit;
            }
            if (list.Count > text.Length) list.RemoveAll(l => { if (l.T.gameObject.activeSelf) return false; Destroy(l.T.gameObject); return true; });
        }

        /// <summary>Rolls the digits. Leading places stay hidden until the amount reaches them; a digit that changes gives a small jump.</summary>
        private void SetAmount(long cents)
        {
            _shown = cents;
            string full = GalaxyRaidRules.Money(_cents), now = GalaxyRaidRules.Money(cents);
            int pad = full.Length - now.Length;
            for (int i = 0; i < _amount.Count && i < full.Length; i++)
            {
                char c = i < pad ? ' ' : now[i - pad];
                var l = _amount[i];
                if (l.C == c) continue;
                if (c != ' ' && l.Punch < 0.35f) l.Punch = 0.45f;
                l.C = c;
                l.T.text = c == ' ' ? "" : c.ToString();
            }
        }

        private Vector2 _bulbRoom;
        private void PlaceBulbs()
        {
            _bulbRoom = _root.rect.size;
            float w = _root.rect.width - 44f, h = _root.rect.height - 44f, len = 2f * (w + h);
            for (int i = 0; i < _bulbs.Count; i++)
            {
                float s = len * i / _bulbs.Count;
                Vector2 p = s < w ? new Vector2(s, h) : s < w + h ? new Vector2(w, h - (s - w)) : s < 2 * w + h ? new Vector2(w - (s - w - h), 0f) : new Vector2(0f, s - 2 * w - h);
                _bulbs[i].rectTransform.anchoredPosition = p - new Vector2(w, h) * 0.5f;
            }
        }

        private static float Back(float k) { k = Mathf.Clamp01(k) - 1f; return 1f + k * k * (2.9f * k + 1.9f); }   // runs past the end a little, then settles
        private static Color Fade(Color c, float a) { c.a *= a; return c; }

        // ==================================================================== sound

        private AudioSource Source(bool loop, float volume)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.volume = volume; s.spatialBlend = 0f;
            return s;
        }

        private void Cue(string clip, float volume, float pitch = 1f)
        {
            var c = Resources.Load<AudioClip>("Audio/" + clip);
            if (c == null) return;
#if UNITY_EDITOR
            Cues.Add(_t.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "|" + clip + "|" + volume.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
#endif
            _one.pitch = 1f;
            if (Mathf.Abs(pitch - 1f) < 0.01f) { _one.PlayOneShot(c, volume); return; }
            var go = new GameObject("JackpotCue");           // its own source, so a change of pitch never bends the other sounds
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.spatialBlend = 0f; s.clip = c; s.volume = volume; s.pitch = pitch; s.Play();
            Destroy(go, c.length / pitch + 0.2f);
        }

        private void Loop(AudioSource s, string clip, float volume)
        {
            var c = Resources.Load<AudioClip>("Audio/" + clip);
            if (c == null) return;
#if UNITY_EDITOR
            Cues.Add(_t.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "|" + clip + "|" + volume.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
#endif
            s.clip = c; s.volume = volume; s.Play();
        }

        private void Say(string line, float delay)
        {
#if UNITY_EDITOR
            Cues.Add((_t + delay).ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "|Announcer/" + line + "|1.00");
#endif
            SoundManager.Instance?.Say(line, true, delay);
        }

        // ==================================================================== parts

        private static Sprite ToSprite(Texture2D t) => t == null ? null : Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static Sprite Load(string path)
        {
            if (!Sprites.TryGetValue(path, out var s) || s == null) Sprites[path] = s = ToSprite(Resources.Load<Texture2D>(path));
            return s;
        }
        private static Sprite Art(string name) => Load("Jackpot/" + name);
        private static Sprite Fx(string name) => Load("FX/" + name);

        private static void Set(SpriteRenderer r, Sprite s) { r.sprite = s; r.enabled = s != null; }

        private static void Fit(SpriteRenderer r, float w, float h)
        {
            if (r.sprite == null) return;
            var b = r.sprite.bounds.size;
            r.transform.localScale = new Vector3(w / b.x, h / b.y, 1f);
        }

        private static SpriteRenderer Flat(Transform parent, string name, Sprite s, float z, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = s; r.sortingOrder = order;
            return r;
        }

        private static GameObject Prop(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        private static Light Lamp(Transform parent, Vector3 pos, Color c, float power)
        {
            var l = new GameObject("Lamp").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = pos;
            l.type = LightType.Point; l.range = 30f; l.intensity = power; l.color = c;
            return l;
        }

        private static Material MoneyMat(string art, float smooth)
        {
            if (MoneyMats.TryGetValue(art, out var m) && m != null) return m;
            m = PictureMat(art, 0.5f);
            m.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.85f));
            m.SetFloat("_Smoothness", smooth);
            m.enableInstancing = true;
            return MoneyMats[art] = m;
        }

        /// <summary>A picture that lights itself, so it is bright and readable whatever the lamps do.</summary>
        private static Material PictureMat(string art, float glow)
        {
            var tex = art == null ? null : Resources.Load<Texture2D>("Jackpot/" + art);
            var m = RuntimeMaterials.New("GlowLit", "Universal Render Pipeline/Lit");
            m.SetTexture("_BaseMap", tex); m.SetTexture("_EmissionMap", tex);
            m.SetColor("_BaseColor", Color.black);
            m.SetColor("_EmissionColor", Color.white * glow);
            m.SetFloat("_Smoothness", 0f);
            return m;
        }

        private static Mesh CoinMesh
        {
            get
            {
                if (_coinMesh != null) return _coinMesh;
                const int n = 26; const float r = 0.5f, h = 0.05f;
                var v = new List<Vector3>(); var no = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
                for (int side = -1; side <= 1; side += 2)
                {
                    int c = v.Count;
                    v.Add(new Vector3(0, 0, side * h)); no.Add(new Vector3(0, 0, side)); uv.Add(new Vector2(0.5f, 0.5f));
                    for (int i = 0; i <= n; i++)
                    {
                        float a = i * Mathf.PI * 2f / n; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        v.Add(new Vector3(d.x * r, d.y * r, side * h)); no.Add(new Vector3(0, 0, side)); uv.Add(new Vector2(0.5f - side * d.x * 0.5f, 0.5f + d.y * 0.5f));
                        if (i > 0) { if (side > 0) tr.AddRange(new[] { c, c + i, c + i + 1 }); else tr.AddRange(new[] { c, c + i + 1, c + i }); }
                    }
                }
                int e = v.Count;
                for (int i = 0; i <= n; i++)
                {
                    float a = i * Mathf.PI * 2f / n; var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    v.Add(d * r - Vector3.forward * h); v.Add(d * r + Vector3.forward * h); no.Add(d); no.Add(d);
                    uv.Add(new Vector2(0.5f, i % 2 == 0 ? 0.93f : 0.90f)); uv.Add(new Vector2(0.52f, i % 2 == 0 ? 0.93f : 0.90f));
                    if (i > 0) { int q = e + i * 2; tr.AddRange(new[] { q - 2, q, q - 1, q - 1, q, q + 1 }); }
                }
                _coinMesh = new Mesh { name = "JackpotCoin" };
                _coinMesh.SetVertices(v); _coinMesh.SetNormals(no); _coinMesh.SetUVs(0, uv); _coinMesh.SetTriangles(tr, 0);
                _coinMesh.RecalculateBounds();
                return _coinMesh;
            }
        }

        /// <summary>A curled bank note with a front and a back.</summary>
        private static Mesh BillMesh
        {
            get
            {
                if (_billMesh != null) return _billMesh;
                const int n = 10;
                var v = new List<Vector3>(); var no = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
                for (int side = 0; side < 2; side++)
                {
                    int b = v.Count;
                    for (int i = 0; i <= n; i++)
                    {
                        float k = i / (float)n, x = k - 0.5f, z = Mathf.Sin(k * Mathf.PI * 1.6f) * 0.13f, slope = Mathf.Cos(k * Mathf.PI * 1.6f) * 0.13f * Mathf.PI * 1.6f;
                        var nn = new Vector3(slope, 0f, -1f).normalized * (side == 0 ? 1f : -1f);
                        for (int j = 0; j < 2; j++) { v.Add(new Vector3(x, (j - 0.5f) * 0.4375f, z)); no.Add(nn); uv.Add(new Vector2(side == 0 ? k : 1f - k, j)); }
                        if (i == 0) continue;
                        int q = b + i * 2;
                        if (side == 0) tr.AddRange(new[] { q - 2, q - 1, q, q, q - 1, q + 1 }); else tr.AddRange(new[] { q - 2, q, q - 1, q, q + 1, q - 1 });
                    }
                }
                _billMesh = new Mesh { name = "JackpotBill" };
                _billMesh.SetVertices(v); _billMesh.SetNormals(no); _billMesh.SetUVs(0, uv); _billMesh.SetTriangles(tr, 0);
                _billMesh.RecalculateBounds();
                return _billMesh;
            }
        }

        private static RectTransform NewRect(RectTransform parent, string name)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static Image Img(RectTransform parent, string name, Sprite s, Color c)
        {
            var i = NewRect(parent, name).gameObject.AddComponent<Image>();
            i.sprite = s; i.color = c; i.raycastTarget = false;
            return i;
        }

        private static TextMeshProUGUI Label(RectTransform parent, string name, float size)
        {
            var rt = NewRect(parent, name);
            rt.sizeDelta = new Vector2(1200f, size * 1.5f);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.alignment = TextAlignmentOptions.Center;
            t.fontSize = size;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }

#if UNITY_EDITOR
        // -------------------------------------------------------------------- editor only: filming the show for review
        public static float FilmStep;
        public static readonly List<string> Cues = new List<string>();

        /// <summary>Draws the current moment of the show into a picture.</summary>
        public static void FilmFrame(Camera uiCam, RenderTexture to)
        {
            if (_instance == null || !IsOpen) return;
            var canvas = _instance._canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = uiCam; canvas.planeDistance = 5f;
            uiCam.targetTexture = to;
            Canvas.ForceUpdateCanvases();
            _instance.PlaceBulbs();
            Canvas.ForceUpdateCanvases();
            _instance._cam.Render();
            uiCam.Render();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }
#endif
    }
}
