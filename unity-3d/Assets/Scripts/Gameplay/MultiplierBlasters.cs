using UnityEngine;
using UnityEngine.UI;
using TMPro;
using FishShooter.UI;
using FishShooter.Audio;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// The two side cannons, one at each end of the console. They are built exactly like the middle SPACE BLASTER
    /// (CannonSkin): the same art, drawn on the dashboard's design grid so the base sits inside the bar on any screen,
    /// with a barrel that turns toward whatever the player is aiming at and kicks back on every shot.
    ///
    /// Tap one to bet at that multiplier (x2 / x3): every shot then costs and pays that many times the bet, so the
    /// odds stay fair. Tap it again (or pick the other) to go back to the middle cannon's x1.
    /// The plate under each one shows live numbers: what a shot costs at the current bet, and which cannon is firing.
    /// Self-contained: no scene setup.
    /// </summary>
    public class MultiplierBlasters : MonoBehaviour
    {
        // ---------- placement, in the dashboard's design pixels (1672 x 941, the grid the console is drawn on) ----------
        const float Scale = 0.6f;        // of the middle cannon
        const float BodyHalfH = 126f;    // Cannon_Body is 392 x 252 design px and is drawn centred on its pivot
        const float BarSink = 26f;       // how far the base sits below the bar's top edge (the middle cannon's own depth)
        const float MuzzleUp = 185f;     // pivot to barrel tip, as on the middle cannon
        const float LeftX = 180f, RightX = 1492f;
        const float PlateDrop = 34f;     // the label sits this far below the pivot, on the bar's face

        /// <summary>Pivot height: chosen so the base sinks into the bar exactly as deep as the middle cannon's.</summary>
        static float PivotY { get { return CashWorldDashboard.ConsoleTop + BarSink - BodyHalfH * Scale; } }

        [Tooltip("Plane in front of the play lane, matching the middle cannon.")]
        public float depth = -3f;
        [Tooltip("Turn limit either side of straight up, degrees.")]
        public float maxAngle = 72f;
        public float turnSpeed = 16f;
        public float recoil = 9f;        // design pixels, as on the middle cannon

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Resources.Load<Sprite>("HUD/Cannon_Body") == null) return;   // no cannon art -> skip
            if (FindAnyObjectByType<PlayerCannon>() == null) return;
            if (FindAnyObjectByType<MultiplierBlasters>() != null) return;
            new GameObject("MultiplierBlasters").AddComponent<MultiplierBlasters>();
        }

        /// <summary>One side cannon.</summary>
        private class Gun
        {
            public int Mult;
            public float DesignX;
            public Transform Body, Barrel;
            public SpriteRenderer BodySr, BarrelSr;
            public TextMeshProUGUI Cost, Badge;
            public float Angle, Kick;
            public Vector3 Muzzle;
            public int ShownBet = -1;
            public bool ShownOn;
        }

        private static MultiplierBlasters _instance;
        private Gun _left, _right;
        private PlayerCannon _cannon;
        private Camera _cam;
        private int _active = 1;
        private int _nextGun;
        private bool _built;

        private void Start()
        {
            _instance = this;
            GameManager.ShotMultiplier = 1;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            GameManager.ShotMultiplier = 1;
        }

        // ---------------- Build ----------------

        private bool Build()
        {
            var dash = CashWorldDashboard.Instance;
            if (dash == null || dash.Root == null) return false;           // the console builds first; wait for it
            _cannon = FindAnyObjectByType<PlayerCannon>();
            if (_cannon == null) return false;

            _left = MakeGun("x2", 2, LeftX, dash.Root);
            _right = MakeGun("x3", 3, RightX, dash.Root);
            _cannon.Fired += OnFired;
            Refresh();
            return true;
        }

        private Gun MakeGun(string name, int mult, float designX, RectTransform hudRoot)
        {
            var g = new Gun();
            g.Mult = mult;
            g.DesignX = designX;

            var root = new GameObject("SideCannon_" + name).transform;
            root.SetParent(transform, false);
            // barrel behind the body, same order as the middle cannon
            g.Barrel = Piece("Barrel", "HUD/Cannon_Barrel", root, 9, out g.BarrelSr);
            g.Body = Piece("Body", "HUD/Cannon_Body", root, 10, out g.BodySr);

            // Tap area and plate live on the dashboard itself, so they line up with the art on any screen.
            float w = 392f * Scale, h = 252f * Scale;
            var hot = Design(hudRoot, "Tap_" + name, designX - w * 0.5f, PivotY - h * 0.5f, w, h);
            var img = hot.gameObject.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0f);                          // invisible, but it swallows the tap so nothing fires
            img.raycastTarget = true;
            var btn = hot.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(delegate { Toggle(mult); });

            g.Cost = Text(hudRoot, "Cost_" + name, designX - 130f, PivotY + PlateDrop, 260f, 46f, 34f);
            g.Badge = Text(hudRoot, "Badge_" + name, designX - 130f, PivotY + PlateDrop + 40f, 260f, 34f, 24f);
            return g;
        }

        private static Transform Piece(string name, string sprite, Transform parent, int order, out SpriteRenderer sr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Resources.Load<Sprite>(sprite);
            sr.sortingOrder = order;
            return go.transform;
        }

        /// <summary>A box placed in design pixels on the console grid (origin top-left), anchored to the bottom edge.</summary>
        private static RectTransform Design(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, CashWorldDashboard.RefH - y);
            return rt;
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, float x, float y, float w, float h, float size)
        {
            var rt = Design(parent, name, x, y, w, h);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.alignment = TextAlignmentOptions.Center;
            t.fontSize = size;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            return t;
        }

        // ---------------- Live numbers ----------------

        /// <summary>
        /// Keeps each plate in step with the game: the cost of one shot from that cannon at the bet showing on the
        /// console, and which cannon is firing. Called whenever the bet or the choice changes.
        /// </summary>
        private void Refresh()
        {
            RefreshGun(_left);
            RefreshGun(_right);
        }

        private void RefreshGun(Gun g)
        {
            if (g == null || g.Cost == null) return;
            int bet = GameManager.Instance != null ? GameManager.Instance.CurrentBet : 0;
            bool on = _active == g.Mult;
            if (g.ShownBet == bet && g.ShownOn == on) return;               // nothing changed: leave the text alone
            g.ShownBet = bet;
            g.ShownOn = on;

            CasinoText.Apply(g.Cost, GalaxyRaidRules.Money((long)bet * g.Mult), CasinoText.Style.Win, on ? new Color(1f, 0.9f, 0.35f) : new Color(0.62f, 0.68f, 0.78f));
            CasinoText.Apply(g.Badge, on ? "x" + g.Mult + " FIRING" : "x" + g.Mult + " SHOT",
                             CasinoText.Style.Info, on ? new Color(1f, 0.82f, 0.25f) : new Color(0.55f, 0.62f, 0.72f));

            // the chosen cannon lights up; the other sits dark, like a cannon that is not loaded
            Color tint = on ? Color.white : new Color(0.55f, 0.6f, 0.7f);
            if (g.BodySr != null) g.BodySr.color = tint;
            if (g.BarrelSr != null) g.BarrelSr.color = tint;
        }

        private void Toggle(int mult)
        {
            _active = (_active == mult) ? 1 : mult;
            GameManager.ShotMultiplier = _active;
            SoundManager.Instance?.PlayBetChange();
            Refresh();
        }

        // ---------------- Firing ----------------

        private void OnFired()
        {
            // the cannon that is firing kicks back; at x1 the two side cannons take turns backing up the middle one
            Gun g = _active == 2 ? _left : _active == 3 ? _right : ((_nextGun++ & 1) == 0 ? _left : _right);
            if (g != null) g.Kick = recoil;
        }

        /// <summary>
        /// The side cannons join the shot: one of them sends its own lightning at the same target.
        /// Visual only; the shot itself is the middle cannon's.
        /// </summary>
        public static void FireAlong(Vector3 target)
        {
            if (_instance == null || !_instance._built) return;
            Gun g = _instance._active == 2 ? _instance._left
                  : _instance._active == 3 ? _instance._right
                  : ((_instance._nextGun & 1) == 0 ? _instance._left : _instance._right);
            if (g == null) return;
            ImpactFx.Lightning(g.Muzzle, target);
        }

        // ---------------- Draw ----------------

        private void LateUpdate()
        {
            if (!_built)
            {
                _built = Build();
                if (!_built) return;
            }
            if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }

            Refresh();                                                      // cheap: only writes when a number changes

            float s = CashWorldDashboard.FitScale;

            // where the player is aiming, in screen pixels: both cannons turn toward the same point, from their own ends
            Vector2 aimScreen = Vector2.zero;
            bool hasAim = false;
            Vector3 aimWorld;
            if (_cannon != null && _cannon.TryGetAim(out aimWorld))
            {
                Vector3 a = _cam.WorldToScreenPoint(aimWorld);
                aimScreen = new Vector2(a.x, a.y);
                hasAim = true;
            }

            Draw(_left, s, aimScreen, hasAim);
            Draw(_right, s, aimScreen, hasAim);
        }

        private void Draw(Gun g, float s, Vector2 aimScreen, bool hasAim)
        {
            if (g == null || g.Body == null) return;

            // the pivot on screen, from the same design grid the console is drawn on
            Vector2 pivotScreen = new Vector2(
                Screen.width * 0.5f + (g.DesignX - CashWorldDashboard.RefW * 0.5f) * s,
                (CashWorldDashboard.RefH - PivotY) * s);
            Vector3 pivotWorld = ScreenToPlane(pivotScreen, depth);
            float dist = Vector3.Distance(_cam.transform.position, pivotWorld);
            float worldPerPixel = 2f * dist * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            float scale = worldPerPixel * s * 100f * Scale;                 // 100 px per unit in the sprites

            float target = g.Angle;
            if (hasAim)
            {
                Vector2 d = aimScreen - pivotScreen;
                if (d.sqrMagnitude > 4f) target = Mathf.Clamp(Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, -maxAngle, maxAngle);
            }
            g.Angle = Mathf.LerpAngle(g.Angle, target, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
            g.Kick = Mathf.MoveTowards(g.Kick, 0f, Time.deltaTime * 60f);

            Quaternion face = _cam.transform.rotation;
            g.Body.position = pivotWorld;
            g.Body.rotation = face;
            g.Body.localScale = Vector3.one * scale;

            Quaternion turn = face * Quaternion.Euler(0f, 0f, -g.Angle);
            g.Barrel.rotation = turn;
            g.Barrel.localScale = Vector3.one * scale;
            g.Barrel.position = pivotWorld - (turn * Vector3.up) * (g.Kick / 100f * scale);
            g.Muzzle = g.Barrel.position + (turn * Vector3.up) * (MuzzleUp / 100f * scale);
        }

        private Vector3 ScreenToPlane(Vector2 screen, float z)
        {
            Ray r = _cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            var plane = new Plane(Vector3.forward, new Vector3(0f, 0f, z));
            float t;
            return plane.Raycast(r, out t) ? r.GetPoint(t) : r.GetPoint(20f);
        }
    }
}
