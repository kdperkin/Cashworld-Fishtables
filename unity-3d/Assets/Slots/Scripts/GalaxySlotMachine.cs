using System.Collections;
using System.Collections.Generic;
using FishShooter.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CashWorld.Slots
{
    /// <summary>One reel symbol: a 3D CashWorld character, its colour and what it pays.</summary>
    [System.Serializable]
    public class SlotSymbol
    {
        public string id;
        public string label;                       // shown under WILD / BONUS symbols
        public GameObject prefab;                  // a character prefab; only its "Model" child is used
        public Color color = Color.white;
        public int[] pays = { 5, 10, 25 };         // times the line bet, for 3 / 4 / 5 in a row
        public int weight = 10;                    // how often it lands
        public bool wild, bonus;
        public float yaw = 155f;                   // which way it faces on the reel
        public float size = 1.0f;                  // fine-tune per model
    }

    /// <summary>
    /// CashWorld Slots preview: a 3D slot cabinet built at run time from the CashWorld characters, effects and sounds.
    /// 5 reels x 3 rows, 10 paylines, wilds and a bonus scatter. DEMO ONLY: a practice balance, not connected to the
    /// points server yet (that comes once the maths and the pay table are agreed).
    /// Built by CashWorld > Slots > Build Preview Scene.
    /// </summary>
    public class GalaxySlotMachine : MonoBehaviour
    {
        [Header("Symbols")]
        public List<SlotSymbol> symbols = new List<SlotSymbol>();

        [Header("Look")]
        public Texture2D backdrop;
        public string title = "CASHWORLD";
        public string subtitle = "GALAXY FORTUNE";

        [Header("Layout")]
        public float cellW = 2.3f, cellH = 2.05f;
        public const int Reels = 5, Rows = 3;

        [Header("Play (demo)")]
        public float startBalance = 1000f;
        public float[] bets = { 0.5f, 1f, 2f, 5f, 10f };
        public int betIndex = 1;
        [Tooltip("Preview only: spins by itself every few seconds.")] public bool previewAutoSpin;
        [Tooltip("Preview only: this spin number lands a big win so the win show can be seen. 0 = off.")] public int previewBigWinOnSpin;

        // 10 paylines, row index per reel (0 = top, 1 = middle, 2 = bottom)
        private static readonly int[][] Lines =
        {
            new[] { 1, 1, 1, 1, 1 }, new[] { 0, 0, 0, 0, 0 }, new[] { 2, 2, 2, 2, 2 },
            new[] { 0, 1, 2, 1, 0 }, new[] { 2, 1, 0, 1, 2 }, new[] { 0, 0, 1, 2, 2 },
            new[] { 2, 2, 1, 0, 0 }, new[] { 1, 0, 0, 0, 1 }, new[] { 1, 2, 2, 2, 1 }, new[] { 0, 1, 1, 1, 0 },
        };
        private static readonly Color[] LineColors =
        {
            new Color(1f, 0.82f, 0.25f), new Color(0.3f, 0.95f, 1f), new Color(1f, 0.35f, 0.8f), new Color(0.5f, 1f, 0.4f),
            new Color(1f, 0.55f, 0.2f), new Color(0.65f, 0.5f, 1f), new Color(0.2f, 1f, 0.75f), new Color(1f, 0.3f, 0.35f),
            new Color(0.95f, 0.95f, 0.5f), new Color(0.4f, 0.7f, 1f),
        };

        private class Cell
        {
            public Transform root, pivot;
            public Renderer tile;
            public readonly Dictionary<int, GameObject> models = new Dictionary<int, GameObject>();
            public int symbol = -1;
            public float phase;
            public bool highlight;
            public TextMeshPro label;
        }

        private class Reel
        {
            public Transform root;
            public Cell[] cells;           // cells[0] = spare above the window, cells[k + 1] = visible row k
            public float offset, speed;
            public bool spinning, landing;
        }

        private readonly Reel[] _reels = new Reel[Reels];
        private int[,] _grid = new int[Reels, Rows];
        private float _balance, _win;
        private bool _busy;
        private int _spinCount;
        private float _idleTimer;
        private Camera _cam;
        private AudioSource _sfx, _loop;
        private TextMeshPro _balanceText, _winText, _betText, _message;
        private Transform _spinButton, _betDown, _betUp;
        private readonly List<Renderer> _bulbs = new List<Renderer>();
        private readonly List<GameObject> _lineObjs = new List<GameObject>();
        private MaterialPropertyBlock _mpb;
        private Texture2D _tileTex;
        private Material _tileMat, _gold, _goldBright, _trimTeal, _trimPink, _dark, _glass;
        private int _wildIndex = -1, _bonusIndex = -1, _totalWeight;
        private Transform _banner;

        private float Bet => bets[Mathf.Clamp(betIndex, 0, bets.Length - 1)];
        private float LineBet => Bet / Lines.Length;
        private float Top => Rows * cellH * 0.5f;
        private float RowY(int k) => (1 - k) * cellH;            // k = 0 top, 1 middle, 2 bottom, -1 the spare above
        private float ReelX(int r) => (r - (Reels - 1) * 0.5f) * cellW;

        // ------------------------------------------------------------------ build

        private void Start()
        {
            Application.runInBackground = true;
            _cam = Camera.main;
            _mpb = new MaterialPropertyBlock();
            _balance = startBalance;
            for (int i = 0; i < symbols.Count; i++)
            {
                if (symbols[i].wild) _wildIndex = i;
                if (symbols[i].bonus) _bonusIndex = i;
                _totalWeight += Mathf.Max(1, symbols[i].weight);
            }
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _loop = gameObject.AddComponent<AudioSource>();
            _loop.playOnAwake = false; _loop.loop = true; _loop.volume = 0.28f;

            BuildMaterials();
            BuildBackdrop();
            BuildCabinet();
            BuildReels();
            BuildDeck();
            UpdateHud();
            ShowMessage("PRESS SPIN", CasinoText.Style.Info);
        }

        private void BuildMaterials()
        {
            _gold = GalaxyFx.GlowMaterial(new Color(1f, 0.74f, 0.28f), 0.35f);
            _gold.SetFloat("_Metallic", 0.75f); _gold.SetFloat("_Smoothness", 0.85f);
            _goldBright = GalaxyFx.GlowMaterial(new Color(1f, 0.78f, 0.3f), 1.1f);
            _goldBright.SetFloat("_Metallic", 0.6f); _goldBright.SetFloat("_Smoothness", 0.9f);
            _trimTeal = GalaxyFx.GlowMaterial(new Color(0.2f, 0.9f, 1f), 1.8f);
            _trimPink = GalaxyFx.GlowMaterial(new Color(1f, 0.25f, 0.75f), 1.8f);
            _dark = GalaxyFx.GlowMaterial(new Color(0.035f, 0.05f, 0.11f), 0f);
            _dark.SetFloat("_Metallic", 0.4f); _dark.SetFloat("_Smoothness", 0.7f);
            _glass = GalaxyFx.GlowMaterial(new Color(0.02f, 0.04f, 0.1f), 0.05f, 0.82f);

            // soft neon-framed tile behind every symbol
            const int N = 128;
            _tileTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = Mathf.Abs(x - (N - 1) * 0.5f) / (N * 0.5f), dy = Mathf.Abs(y - (N - 1) * 0.5f) / (N * 0.5f);
                    float r = 0.18f;   // rounded corners
                    float qx = Mathf.Max(dx - (1f - r), 0f), qy = Mathf.Max(dy - (1f - r), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(dx - (1f - r), dy - (1f - r)), 0f); // signed distance to the rounded box edge (<0 inside)
                    float edge = r - 0.04f;
                    float a = d > edge ? 0f : 0.16f + 0.84f * Mathf.Clamp01(1f - Mathf.Abs(d - (edge - 0.05f)) / 0.05f);
                    float glow = Mathf.Clamp01(1f - (Mathf.Sqrt(dx * dx + dy * dy) / 1.1f)) * 0.25f;
                    px[y * N + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a + (d > edge ? 0f : glow)));
                }
            _tileTex.SetPixels32(px); _tileTex.Apply();
            _tileMat = RuntimeMaterials.New("GlowLitTransparent", "Universal Render Pipeline/Lit");
            _tileMat.SetTexture("_BaseMap", _tileTex);
            _tileMat.SetTexture("_EmissionMap", _tileTex);
            _tileMat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.8f));
            _tileMat.EnableKeyword("_EMISSION");
        }

        private GameObject Box(string name, Vector3 pos, Vector3 size, Material m, Transform parent = null, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent ? parent : transform, false);
            go.transform.localPosition = pos; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!collider) Destroy(go.GetComponent<Collider>());
            return go;
        }

        private TextMeshPro Text(string name, Vector3 pos, Vector2 box, string text, CasinoText.Style style, float maxSize = 10f, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent ? parent : transform, false);
            go.transform.localPosition = pos;
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = box;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true; t.fontSizeMin = 0.5f; t.fontSizeMax = maxSize;
            CasinoText.Apply(t, text, style);
            return t;
        }

        private void BuildBackdrop()
        {
            if (backdrop == null) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Backdrop";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localPosition = new Vector3(0f, 0.5f, 16f);
            float h = 26f, w = h * backdrop.width / Mathf.Max(1f, backdrop.height);
            q.transform.localScale = new Vector3(Mathf.Max(w, 46f), Mathf.Max(h, 46f * backdrop.height / Mathf.Max(1f, backdrop.width)), 1f);
            var m = RuntimeMaterials.New("Line", "Sprites/Default");
            m.mainTexture = backdrop;
            m.color = new Color(0.62f, 0.62f, 0.72f);
            q.GetComponent<Renderer>().sharedMaterial = m;
            q.AddComponent<SlotBackdropDrift>();
        }

        private void BuildCabinet()
        {
            float W = Reels * cellW, H = Rows * cellH;
            // window back panel and soft glow behind the reels
            Box("Window", new Vector3(0f, 0f, 1.8f), new Vector3(W + 0.3f, H + 0.3f, 0.1f), _glass);
            // reel separators
            for (int r = 1; r < Reels; r++)
                Box("Separator", new Vector3(ReelX(r) - cellW * 0.5f, 0f, 0.35f), new Vector3(0.045f, H, 0.06f), _gold);
            // gold frame and neon trim
            float t = 0.32f;
            Box("FrameTop", new Vector3(0f, H * 0.5f + t * 0.5f, 0f), new Vector3(W + 2 * t, t, 0.8f), _gold);
            Box("FrameBottom", new Vector3(0f, -H * 0.5f - t * 0.5f, 0f), new Vector3(W + 2 * t, t, 0.8f), _gold);
            Box("FrameLeft", new Vector3(-W * 0.5f - t * 0.5f, 0f, 0f), new Vector3(t, H + 2 * t, 0.8f), _gold);
            Box("FrameRight", new Vector3(W * 0.5f + t * 0.5f, 0f, 0f), new Vector3(t, H + 2 * t, 0.8f), _gold);
            float n = 0.07f;
            Box("TrimTop", new Vector3(0f, H * 0.5f - n * 0.5f, -0.1f), new Vector3(W, n, 0.1f), _trimTeal);
            Box("TrimBottom", new Vector3(0f, -H * 0.5f + n * 0.5f, -0.1f), new Vector3(W, n, 0.1f), _trimTeal);
            Box("TrimLeft", new Vector3(-W * 0.5f + n * 0.5f, 0f, -0.1f), new Vector3(n, H, 0.1f), _trimTeal);
            Box("TrimRight", new Vector3(W * 0.5f - n * 0.5f, 0f, -0.1f), new Vector3(n, H, 0.1f), _trimTeal);

            // marquee on top (it also hides the reels' spare symbols above the window)
            float my = H * 0.5f + t + 1.35f;
            Box("Marquee", new Vector3(0f, my, 0.05f), new Vector3(W + 2 * t + 1.9f, 2.7f, 0.7f), _dark);
            Box("MarqueeEdgeTop", new Vector3(0f, my + 1.35f, -0.25f), new Vector3(W + 2 * t + 1.9f, 0.14f, 0.3f), _gold);
            Box("MarqueeNeon", new Vector3(0f, my - 1.1f, -0.32f), new Vector3(W * 0.82f, 0.06f, 0.06f), _trimPink);
            var ttl = Text("Title", new Vector3(0f, my + 0.3f, -0.42f), new Vector2(10.5f, 1.55f), title, CasinoText.Style.Title, 16f);
            ttl.characterSpacing = 6f;
            Text("Subtitle", new Vector3(0f, my - 0.62f, -0.42f), new Vector2(7f, 0.55f), subtitle, CasinoText.Style.Info, 6f).characterSpacing = 18f;

            // pillars with chasing bulbs
            float px = W * 0.5f + t + 0.55f, pTop = my + 1.35f, pBottom = -H * 0.5f - t - 2.9f, ph = pTop - pBottom;
            for (int s = -1; s <= 1; s += 2)
            {
                Box("Pillar", new Vector3(s * px, (pTop + pBottom) * 0.5f, 0.05f), new Vector3(0.95f, ph, 0.9f), _dark);
                Box("PillarGold", new Vector3(s * (px + 0.47f * s * s), (pTop + pBottom) * 0.5f, -0.2f), new Vector3(0.08f, ph, 0.5f), _gold);
                int count = Mathf.FloorToInt((ph - 0.6f) / 0.62f);
                for (int i = 0; i < count; i++)
                {
                    var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    b.name = "Bulb";
                    Destroy(b.GetComponent<Collider>());
                    b.transform.SetParent(transform, false);
                    b.transform.localPosition = new Vector3(s * px, pTop - 0.45f - i * 0.62f, -0.48f);
                    b.transform.localScale = Vector3.one * 0.3f;
                    var r = b.GetComponent<Renderer>();
                    r.sharedMaterial = GalaxyFx.GlowMaterial(i % 2 == 0 ? new Color(1f, 0.8f, 0.3f) : new Color(0.3f, 0.9f, 1f), 3f);
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _bulbs.Add(r);
                }
            }
        }

        private void BuildReels()
        {
            for (int r = 0; r < Reels; r++)
            {
                var reel = new Reel { root = new GameObject("Reel " + (r + 1)).transform, cells = new Cell[Rows + 1] };
                reel.root.SetParent(transform, false);
                reel.root.localPosition = new Vector3(ReelX(r), 0f, 0.7f);
                for (int i = 0; i <= Rows; i++)
                {
                    var c = new Cell { root = new GameObject("Cell").transform, phase = Random.value * 10f };
                    c.root.SetParent(reel.root, false);
                    var tile = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    tile.name = "Tile";
                    Destroy(tile.GetComponent<Collider>());
                    tile.transform.SetParent(c.root, false);
                    tile.transform.localPosition = new Vector3(0f, 0f, 0.55f);
                    tile.transform.localScale = new Vector3(cellW * 0.94f, cellH * 0.92f, 1f);
                    c.tile = tile.GetComponent<Renderer>();
                    c.tile.sharedMaterial = _tileMat;
                    c.tile.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    c.pivot = new GameObject("Pivot").transform;
                    c.pivot.SetParent(c.root, false);
                    c.label = Text("Label", new Vector3(0f, -cellH * 0.36f, -0.6f), new Vector2(cellW * 0.8f, 0.42f), "", CasinoText.Style.Title, 3f, c.root);
                    reel.cells[i] = c;
                    SetSymbol(c, PickSymbol(r));
                    c.root.localPosition = new Vector3(0f, RowY(i - 1), 0f);
                }
                _reels[r] = reel;
            }
        }

        private void BuildDeck()
        {
            float W = Reels * cellW, H = Rows * cellH, t = 0.32f;
            float dy = -H * 0.5f - t - 1.45f;
            Box("Deck", new Vector3(0f, dy, 0.05f), new Vector3(W + 2 * t + 1.9f, 2.9f, 0.7f), _dark);
            Box("DeckEdge", new Vector3(0f, dy + 1.45f, -0.27f), new Vector3(W + 2 * t + 1.9f, 0.12f, 0.3f), _gold);
            Box("DeckNeon", new Vector3(0f, dy - 1.32f, -0.32f), new Vector3(W * 0.9f, 0.06f, 0.06f), _trimTeal);
            float z = -0.45f;
            Text("BalanceLabel", new Vector3(-4.45f, dy + 0.58f, z), new Vector2(3.2f, 0.42f), "BALANCE", CasinoText.Style.Info, 3f);
            _balanceText = Text("Balance", new Vector3(-4.45f, dy - 0.12f, z), new Vector2(3.4f, 0.9f), "", CasinoText.Style.Balance, 8f);
            Text("DemoTag", new Vector3(-4.45f, dy - 0.78f, z), new Vector2(3f, 0.32f), "DEMO CREDITS", CasinoText.Style.Tag, 2f).color = new Color(1f, 1f, 1f, 0.55f);
            Text("WinLabel", new Vector3(-0.85f, dy + 0.58f, z), new Vector2(3f, 0.42f), "WIN", CasinoText.Style.Info, 3f);
            _winText = Text("Win", new Vector3(-0.85f, dy - 0.12f, z), new Vector2(3.4f, 0.95f), "", CasinoText.Style.Win, 9f);
            Text("BetLabel", new Vector3(2.35f, dy + 0.58f, z), new Vector2(2.4f, 0.42f), "BET", CasinoText.Style.Info, 3f);
            _betText = Text("Bet", new Vector3(2.35f, dy - 0.12f, z), new Vector2(1.7f, 0.8f), "", CasinoText.Style.Bet, 7f);
            _betDown = RoundButton("BetDown", new Vector3(1.05f, dy - 0.12f, -0.3f), 0.72f, _trimTeal, "-", 5f);
            _betUp = RoundButton("BetUp", new Vector3(3.65f, dy - 0.12f, -0.3f), 0.72f, _trimTeal, "+", 5f);
            _spinButton = RoundButton("SpinButton", new Vector3(5.45f, dy, -0.3f), 1.95f, _goldBright, "SPIN", 9f);
            _message = Text("Message", new Vector3(0f, H * 0.5f + t + 0.05f + 0.0f, -0.6f), new Vector2(7f, 0.45f), "", CasinoText.Style.Info, 3.2f);
            _message.transform.localPosition = new Vector3(-0.85f, dy + 1.08f, -0.45f);
        }

        private Transform RoundButton(string name, Vector3 pos, float diameter, Material m, string label, float labelSize)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(diameter, 0.16f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = m;
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Ring";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            ring.transform.localScale = new Vector3(1.12f, 0.5f, 1.12f);
            ring.GetComponent<Renderer>().sharedMaterial = _dark;
            var t = Text(name + "Label", Vector3.zero, new Vector2(diameter * 0.8f, diameter * 0.42f), label, CasinoText.Style.Button, labelSize);
            t.transform.SetParent(go.transform, true);
            t.transform.position = go.transform.position + new Vector3(0f, 0f, -0.2f);
            t.transform.rotation = Quaternion.identity;
            t.color = name == "SpinButton" ? new Color(0.16f, 0.1f, 0.02f) : Color.white;
            return go.transform;
        }

        // ------------------------------------------------------------------ symbols

        private int PickSymbol(int reel)
        {
            int roll = Random.Range(0, _totalWeight);
            for (int i = 0; i < symbols.Count; i++)
            {
                roll -= Mathf.Max(1, symbols[i].weight);
                if (roll < 0)
                {
                    // wilds land on the middle three reels only
                    if (symbols[i].wild && (reel == 0 || reel == Reels - 1)) return PickSymbol(reel);
                    return i;
                }
            }
            return 0;
        }

        private void SetSymbol(Cell c, int s)
        {
            if (c.symbol == s) return;
            if (c.symbol >= 0 && c.models.TryGetValue(c.symbol, out var old) && old) old.SetActive(false);
            c.symbol = s;
            if (!c.models.TryGetValue(s, out var go) || !go) { go = MakeModel(s, c.pivot); c.models[s] = go; }
            go.SetActive(true);
            var def = symbols[s];
            TileColor(c, def.color, 0.75f);
            c.label.text = "";
            if (def.wild || def.bonus) CasinoText.Apply(c.label, def.label, def.wild ? CasinoText.Style.Title : CasinoText.Style.Combo);
        }

        private GameObject MakeModel(int s, Transform parent)
        {
            var def = symbols[s];
            GameObject src = null;
            if (def.prefab)
            {
                var model = def.prefab.transform.Find("Model");
                src = model ? model.gameObject : def.prefab;
            }
            GameObject go;
            if (src)
            {
                go = Instantiate(src);
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) Destroy(col);
                foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(go.GetComponent<Collider>());
                go.GetComponent<Renderer>().sharedMaterial = GalaxyFx.GlowMaterial(def.color, 2f);
            }
            go.name = def.id;
            // fit the model inside the cell, centred
            var holder = new GameObject(def.id + " Holder").transform;
            holder.SetParent(parent, false);
            go.transform.SetParent(holder, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, def.yaw, 0f) * (src ? src.transform.localRotation : Quaternion.identity);
            go.transform.localScale = src ? src.transform.localScale : Vector3.one;
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                float max = Mathf.Max(b.size.x, b.size.y, b.size.z * 0.6f);
                float target = Mathf.Min(cellW, cellH) * 0.78f * def.size;
                float k = max > 0.0001f ? target / max : 1f;
                go.transform.localScale *= k;
                go.transform.position -= (b.center - holder.position) * k;
                foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return holder.gameObject;
        }

        // ------------------------------------------------------------------ play

        private void Update()
        {
            float now = Time.time;
            // idle motion: each symbol sways and breathes; winners pulse
            foreach (var reel in _reels)
            {
                if (reel == null) continue;
                foreach (var c in reel.cells)
                {
                    float sway = Mathf.Sin(now * 0.9f + c.phase) * 14f;
                    float pulse = c.highlight ? 1f + 0.14f * Mathf.Abs(Mathf.Sin(now * 5f)) : 1f;
                    float stretch = reel.spinning ? 1.3f : 1f;
                    c.pivot.localRotation = Quaternion.Euler(Mathf.Sin(now * 0.7f + c.phase) * 5f, sway + (c.highlight ? now * 120f : 0f), 0f);
                    c.pivot.localScale = new Vector3(pulse / Mathf.Sqrt(stretch), pulse * stretch, pulse);
                    c.pivot.localPosition = new Vector3(0f, Mathf.Sin(now * 1.3f + c.phase) * 0.05f, 0f);
                }
            }
            // chasing bulbs
            int step = Mathf.FloorToInt(now * (_busy ? 12f : 5f));
            for (int i = 0; i < _bulbs.Count; i++)
            {
                bool on = (i + step) % 3 == 0;
                _bulbs[i].GetPropertyBlock(_mpb);
                var baseC = i % 2 == 0 ? new Color(1f, 0.8f, 0.3f) : new Color(0.3f, 0.9f, 1f);
                _mpb.SetColor("_EmissionColor", baseC * (on ? 4.5f : 0.35f));
                _bulbs[i].SetPropertyBlock(_mpb);
            }
            HandleInput();
            if (previewAutoSpin && !_busy) { _idleTimer += Time.deltaTime; if (_idleTimer > 3.2f) { _idleTimer = 0f; SpinNow(); } }
        }

        private void HandleInput()
        {
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) SpinNow();
            var p = Pointer.current;
            if (p == null || !p.press.wasPressedThisFrame || _cam == null) return;
            if (!Physics.Raycast(_cam.ScreenPointToRay(p.position.ReadValue()), out var hit, 200f)) return;
            var tr = hit.transform;
            if (tr == _spinButton) { Press(_spinButton); SpinNow(); }
            else if (tr == _betUp && !_busy) { Press(_betUp); betIndex = Mathf.Min(bets.Length - 1, betIndex + 1); Click(); UpdateHud(); }
            else if (tr == _betDown && !_busy) { Press(_betDown); betIndex = Mathf.Max(0, betIndex - 1); Click(); UpdateHud(); }
        }

        private void Press(Transform button) => StartCoroutine(PressRoutine(button));
        private IEnumerator PressRoutine(Transform b)
        {
            var home = b.localPosition;
            b.localPosition = home + new Vector3(0f, 0f, 0.12f);
            yield return new WaitForSeconds(0.12f);
            b.localPosition = home;
        }

        /// <summary>Spin once (button, space bar, or SendMessage("SpinNow")).</summary>
        public void SpinNow() { if (!_busy) StartCoroutine(SpinRoutine()); }

        private IEnumerator SpinRoutine()
        {
            if (_balance < Bet) { ShowMessage("NOT ENOUGH CREDITS", CasinoText.Style.Warning); yield break; }
            _busy = true;
            _spinCount++;
            _balance -= Bet; _win = 0f;
            UpdateHud();
            ClearWins();
            ShowMessage("GOOD LUCK!", CasinoText.Style.Info);
            Play("01_Lever_Pull", 0.8f);
            _loop.clip = Clip("03_Slot_Reels");
            if (_loop.clip) _loop.Play();

            // decide the result first, then let the reels land on it
            for (int r = 0; r < Reels; r++) for (int k = 0; k < Rows; k++) _grid[r, k] = PickSymbol(r);
            if (previewBigWinOnSpin > 0 && _spinCount == previewBigWinOnSpin) RigPreviewWin();

            float[] stopAt = new float[Reels];
            int bonusSoFar = 0;
            for (int r = 0; r < Reels; r++)
            {
                stopAt[r] = 0.9f + r * 0.32f + (bonusSoFar >= 2 ? 0.9f : 0f);   // tease the last reels when two bonuses are showing
                for (int k = 0; k < Rows; k++) if (_grid[r, k] == _bonusIndex) bonusSoFar++;
                _reels[r].spinning = true; _reels[r].speed = 0f;
            }
            float t = 0f;
            int landed = 0;
            while (landed < Reels)
            {
                t += Time.deltaTime;
                for (int r = 0; r < Reels; r++)
                {
                    var reel = _reels[r];
                    if (!reel.spinning) continue;
                    reel.speed = Mathf.MoveTowards(reel.speed, 30f, 90f * Time.deltaTime);
                    Scroll(reel, r, reel.speed * Time.deltaTime);
                    if (t >= stopAt[r]) { reel.spinning = false; StartCoroutine(Land(reel, r)); landed++; }
                }
                yield return null;
            }
            while (System.Array.Exists(_reels, x => x.landing)) yield return null;
            _loop.Stop();

            yield return StartCoroutine(PayOut());
            _busy = false;
        }

        private void Scroll(Reel reel, int r, float delta)
        {
            int n = Rows + 1;
            reel.offset = (reel.offset + delta) % (n * cellH);
            for (int i = 0; i < n; i++)
            {
                var c = reel.cells[i];
                float y = RowY(-1) - ((i * cellH + reel.offset) % (n * cellH));
                if (y > c.root.localPosition.y + 0.01f) SetSymbol(c, PickSymbol(r));   // wrapped to the top: new symbol
                c.root.localPosition = new Vector3(0f, y, 0f);
                SetTileAlpha(c, 0.25f);
            }
        }

        private IEnumerator Land(Reel reel, int r)
        {
            reel.landing = true;
            reel.offset = 0f;
            for (int k = 0; k < Rows; k++) SetSymbol(reel.cells[k + 1], _grid[r, k]);
            SetSymbol(reel.cells[0], PickSymbol(r));
            float d = 0.32f, t = 0f, drop = cellH * 0.9f;
            while (t < d)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / d);
                float back = 1f + 2.2f * Mathf.Pow(u - 1f, 3f) + 1.2f * Mathf.Pow(u - 1f, 2f);   // ease out with a small overshoot
                for (int i = 0; i <= Rows; i++)
                    reel.cells[i].root.localPosition = new Vector3(0f, RowY(i - 1) + drop * (1f - back), 0f);
                yield return null;
            }
            for (int i = 0; i <= Rows; i++)
            {
                reel.cells[i].root.localPosition = new Vector3(0f, RowY(i - 1), 0f);
                SetTileAlpha(reel.cells[i], 0.75f);
            }
            Play("10_Metal_Clank", 0.45f, 0.9f + r * 0.05f);
            reel.landing = false;
        }

        private void SetTileAlpha(Cell c, float a)
        {
            TileColor(c, symbols[Mathf.Max(0, c.symbol)].color, a);
        }

        private void TileColor(Cell c, Color color, float a)
        {
            c.tile.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", new Color(color.r, color.g, color.b, a));
            _mpb.SetColor("_EmissionColor", color * (a * 1.5f));
            c.tile.SetPropertyBlock(_mpb);
        }

        private void RigPreviewWin()
        {
            int top = 0;
            for (int i = 0; i < symbols.Count; i++) if (!symbols[i].wild && !symbols[i].bonus && symbols[i].pays[2] > symbols[top].pays[2]) top = i;
            for (int r = 0; r < Reels; r++) _grid[r, 1] = (r == 2 && _wildIndex >= 0) ? _wildIndex : top;
        }

        // ------------------------------------------------------------------ wins

        private struct LineWin { public int line, count, symbol; public float amount; }

        private IEnumerator PayOut()
        {
            var wins = new List<LineWin>();
            for (int l = 0; l < Lines.Length; l++)
            {
                int sym = -1, count = 0;
                for (int r = 0; r < Reels; r++)
                {
                    int s = _grid[r, Lines[l][r]];
                    if (s == _bonusIndex) break;
                    if (s == _wildIndex) { count++; continue; }
                    if (sym < 0) { sym = s; count++; }
                    else if (s == sym) count++;
                    else break;
                }
                if (sym < 0) sym = _wildIndex;
                if (count >= 3 && sym >= 0) wins.Add(new LineWin { line = l, count = count, symbol = sym, amount = symbols[sym].pays[count - 3] * LineBet });
            }
            int bonusCount = 0;
            for (int r = 0; r < Reels; r++) for (int k = 0; k < Rows; k++) if (_grid[r, k] == _bonusIndex) bonusCount++;
            float bonusWin = bonusCount >= 3 ? Bet * (bonusCount == 3 ? 5f : bonusCount == 4 ? 20f : 50f) : 0f;

            float total = bonusWin;
            foreach (var w in wins) total += w.amount;
            if (total <= 0f) { ShowMessage("SPIN AGAIN", CasinoText.Style.Info); yield break; }

            float multiple = total / Bet;
            // show each winning line
            foreach (var w in wins)
            {
                var pts = new List<Vector3>();
                for (int r = 0; r < Reels; r++)
                {
                    var cell = _reels[r].cells[Lines[w.line][r] + 1];
                    pts.Add(cell.root.position + new Vector3(0f, 0f, -0.9f));
                    if (r < w.count) cell.highlight = true;
                }
                DrawLine(pts, LineColors[w.line % LineColors.Length]);
                int mr = Mathf.Min(2, w.count - 1);
                var mid = _reels[mr].cells[Lines[w.line][mr] + 1].root.position;
                CasinoFx.Win(mid + new Vector3(0f, 0f, -1.2f), w.amount / LineBet, false, 1.6f);
                Play("11_Arcade_Win_Jingle", 0.7f);
                yield return new WaitForSeconds(0.45f);
            }
            if (bonusWin > 0f)
            {
                for (int r = 0; r < Reels; r++) for (int k = 0; k < Rows; k++) if (_grid[r, k] == _bonusIndex) _reels[r].cells[k + 1].highlight = true;
                ShowBanner("Effects/WinBanners/Coin_Rush");
                Play("09_Jackpot_Chime", 0.9f);
            }
            if (multiple >= 10f)
            {
                ShowBanner("Effects/WinBanners/Big_Win_HD");
                CasinoFx.Win(new Vector3(0f, 0.3f, -2f), multiple * 3f, true, 6f);
                Play("08_Coin_Shower", 0.8f);
                Play("09_Jackpot_Chime", 0.9f);
                ShowMessage(multiple >= 30f ? "MEGA WIN!" : "BIG WIN!", CasinoText.Style.Win);
            }
            else ShowMessage("WINNER!", CasinoText.Style.Win);

            // count the win up, then add it to the balance
            float d = Mathf.Clamp(0.8f + multiple * 0.04f, 0.8f, 3f), t = 0f;
            while (t < d) { t += Time.deltaTime; _win = Mathf.Lerp(0f, total, t / d); UpdateHud(); yield return null; }
            _win = total; _balance += total; UpdateHud();
            Play("07_Coins_Into_Metal_Tray", 0.6f);
            yield return new WaitForSeconds(multiple >= 10f ? 1.6f : 0.6f);
        }

        private void DrawLine(List<Vector3> pts, Color color)
        {
            var go = new GameObject("Payline");
            go.transform.SetParent(transform, true);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = pts.Count;
            lr.SetPositions(pts.ToArray());
            lr.widthMultiplier = 0.13f;
            lr.numCornerVertices = 4; lr.numCapVertices = 4;
            lr.sharedMaterial = GalaxyFx.LineMaterial(color);
            lr.startColor = lr.endColor = color;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _lineObjs.Add(go);
        }

        private void ClearWins()
        {
            foreach (var go in _lineObjs) if (go) Destroy(go);
            _lineObjs.Clear();
            foreach (var reel in _reels) foreach (var c in reel.cells) c.highlight = false;
            if (_banner) Destroy(_banner.gameObject);
        }

        private void ShowBanner(string resource)
        {
            var tex = Resources.Load<Texture2D>(resource);
            if (tex == null) return;
            if (_banner) Destroy(_banner.gameObject);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "WinBanner";
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            q.transform.localPosition = new Vector3(0f, 0.2f, -2.6f);
            var m = RuntimeMaterials.New("Line", "Sprites/Default");
            m.mainTexture = tex;
            q.GetComponent<Renderer>().sharedMaterial = m;
            _banner = q.transform;
            StartCoroutine(BannerRoutine(q.transform, 7.5f * tex.width / Mathf.Max(1f, tex.height), 7.5f));
        }

        private IEnumerator BannerRoutine(Transform b, float w, float h)
        {
            float t = 0f;
            while (b && t < 2.6f)
            {
                t += Time.deltaTime;
                float s = t < 0.35f ? Mathf.SmoothStep(0.2f, 1.08f, t / 0.35f) : t < 0.5f ? Mathf.Lerp(1.08f, 1f, (t - 0.35f) / 0.15f) : 1f;
                float fade = t > 2.1f ? 1f - (t - 2.1f) / 0.5f : 1f;
                b.localScale = new Vector3(w * 0.55f * s, h * 0.55f * s, 1f);
                var r = b.GetComponent<Renderer>();
                if (r) r.sharedMaterial.color = new Color(1f, 1f, 1f, fade);
                yield return null;
            }
            if (b) Destroy(b.gameObject);
        }

        // ------------------------------------------------------------------ hud & sound

        private static string Money(float v) => v.ToString("N2");

        private void UpdateHud()
        {
            if (_balanceText) CasinoText.Apply(_balanceText, Money(_balance), CasinoText.Style.Balance);
            if (_winText) CasinoText.Apply(_winText, _win > 0f ? Money(_win) : "-", CasinoText.Style.Win);
            if (_betText) CasinoText.Apply(_betText, Money(Bet), CasinoText.Style.Bet);
        }

        private void ShowMessage(string text, CasinoText.Style style)
        {
            if (_message) CasinoText.Apply(_message, text, style);
        }

        private static AudioClip Clip(string name) => Resources.Load<AudioClip>("Audio/SlotPack/" + name);
        private void Play(string name, float volume, float pitch = 1f)
        {
            var c = Clip(name);
            if (c == null) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(c, volume);
        }
        private void Click() => Play("05_Arcade_Button", 0.6f);
    }

    /// <summary>Slow drift and breathing on the backdrop so the scene never feels frozen.</summary>
    public class SlotBackdropDrift : MonoBehaviour
    {
        private Vector3 _home, _scale;
        private void Start() { _home = transform.localPosition; _scale = transform.localScale; }
        private void Update()
        {
            float t = Time.time;
            transform.localPosition = _home + new Vector3(Mathf.Sin(t * 0.05f) * 0.8f, Mathf.Sin(t * 0.07f) * 0.4f, 0f);
            transform.localScale = _scale * (1.02f + Mathf.Sin(t * 0.09f) * 0.02f);
        }
    }
}
