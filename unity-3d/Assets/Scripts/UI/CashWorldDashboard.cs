using System.Collections;
using FishShooter.Audio;
using FishShooter.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FishShooter.UI
{
    /// <summary>
    /// The CashWorld dashboard (art from CashWorld_Monster_Awakening_HUD1, titled GALAXY RAID):
    /// title bar, PAUSE, EXIT, and the console - BALANCE, BET -/+, the SPACE BLASTER charge bar, GUN POWER -/+,
    /// WEAPON, SOUND, SETTINGS. The art is laid out in the design's own 1672 x 941 pixels and scaled to the screen width.
    /// The old HUD panels are hidden; its logic keeps running.
    /// </summary>
    public class CashWorldDashboard : MonoBehaviour
    {
        public const float RefW = 1672f, RefH = 941f, ConsoleTop = 690f;
        public const float HudScale = 0.8f;   // whole dashboard and cannon shown at 80% so they take less screen

        /// <summary>The one scale the dashboard and the cannon both use, for any screen shape (phone, tablet, desktop).</summary>
        public static float FitScale => Mathf.Min(Screen.width / RefW, Screen.height / RefH) * HudScale;

        /// <summary>
        /// A point on the dashboard's design grid (1672 x 941, origin top-left) in screen pixels.
        /// Anything drawn outside this canvas uses it to line up with the console on any screen.
        /// </summary>
        public static Vector2 DesignToScreen(float x, float y)
        {
            float s = FitScale;
            return new Vector2(Screen.width * 0.5f + (x - RefW * 0.5f) * s, (RefH - y) * s);
        }

        public static CashWorldDashboard Instance { get; private set; }
        public RectTransform Root { get; private set; }

        private TextMeshProUGUI _balance, _bet, _power, _toast, _soundOff;
        private Image[] _cells;
        private int _charge;
        private const int Cells = 12;
        private const int TapsPerCell = 6;   // was 2: the blaster now fills about three times slower
        private int _tapsToCell;
        private GameObject _settings, _pausePanel, _picker;
        private bool _choosing;
        private Coroutine _toastRoutine;
        private PlayerCannon _cannon;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Instance != null || Resources.Load<Sprite>("HUD/HUD_Console") == null) return;
            new GameObject("CashWorldDashboard").AddComponent<CashWorldDashboard>();
        }

        private void Awake()
        {
            Instance = this;
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;                              // under the big pop-ups (50)
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefW, RefH);
            // Shrink, not width-only: the whole dashboard always fits on the screen, so a phone turned sideways
            // (short and wide) doesn't cut off the bottom bar, and a tablet doesn't leave it floating.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Shrink;
            gameObject.AddComponent<GraphicRaycaster>();
            // everything is laid out in a centred box, scaled from the bottom middle, so it shrinks evenly
            var box = new GameObject("HUDBox", typeof(RectTransform));
            box.transform.SetParent(transform, false);
            var br = (RectTransform)box.transform;
            br.anchorMin = br.anchorMax = new Vector2(0.5f, 0f);
            br.pivot = new Vector2(0.5f, 0f);
            br.sizeDelta = new Vector2(RefW, RefH);
            br.anchoredPosition = Vector2.zero;
            br.localScale = Vector3.one * HudScale;
            Root = br;
        }

        private IEnumerator Start()
        {
            yield return null;                                      // let the old HUD finish its own Start first
            HideOldHud();
            Build();
            _cannon = FindAnyObjectByType<PlayerCannon>();
            if (_cannon != null) _cannon.Fired += OnFired;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnCoinsChanged += OnCoins;
                GameManager.Instance.OnBetChanged += OnBet;
                GameManager.Instance.OnFishCaught += OnCaught;
                OnCoins(GameManager.Instance.BalanceCents);
                OnBet(GameManager.Instance.CurrentBet);
            }
            ShowPower();
            RaidBanner.DockBonusPanel(Root, new Vector2(0.2f, 0f), new Vector2(0, (RefH - ConsoleTop) + 6f), 0.9f);
        }

        private void OnDestroy()
        {
            if (_cannon != null) _cannon.Fired -= OnFired;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnCoinsChanged -= OnCoins;
                GameManager.Instance.OnBetChanged -= OnBet;
                GameManager.Instance.OnFishCaught -= OnCaught;
            }
            if (Instance == this) Instance = null;
        }

        // ---------------- Layout helpers (design pixels, origin top-left) ----------------

        private RectTransform Place(string name, float x, float y, float w, float h, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent != null ? parent : Root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);       // top-left of the reference screen...
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, -y);
            return rt;
        }

        // bottom-anchored version, so the console always sits on the bottom edge whatever the screen shape
        private RectTransform PlaceBottom(string name, float x, float y, float w, float h, Transform parent = null)
        {
            var rt = Place(name, x, y, w, h, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, RefH - y);
            return rt;
        }

        private Image Art(RectTransform rt, string sprite)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Resources.Load<Sprite>("HUD/" + sprite);
            img.preserveAspect = false;
            img.raycastTarget = false;
            return img;
        }

        private TextMeshProUGUI Label(RectTransform rt, CasinoText.Style style, float size)
        {
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.alignment = TextAlignmentOptions.Center;
            t.fontSize = size;
            t.enableAutoSizing = true; t.fontSizeMax = size; t.fontSizeMin = size * 0.5f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            CasinoText.Dress(t, style);
            return t;
        }

        /// <summary>An invisible tap area over a button drawn in the art. It flashes when pressed.</summary>
        private void HotSpot(RectTransform area, System.Action onTap, bool round = false)
        {
            var img = area.GetComponent<Image>();
            bool art = img != null;                                  // pause / exit already show their artwork
            if (!art) { img = area.gameObject.AddComponent<Image>(); img.color = new Color(1f, 1f, 1f, 0f); }
            img.raycastTarget = true;
            var b = area.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { onTap?.Invoke(); StartCoroutine(Press(area, art ? null : img)); });
        }

        private IEnumerator Press(RectTransform area, Image img)
        {
            float t = 0f;
            while (t < 0.18f)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - t / 0.18f;
                if (img != null) img.color = new Color(1f, 0.95f, 0.7f, 0.28f * k);
                area.localScale = Vector3.one * (1f - 0.05f * k);
                yield return null;
            }
            if (img != null) img.color = new Color(1f, 1f, 1f, 0f);
            area.localScale = Vector3.one;
        }

        // ---------------- Build ----------------

        private void Build()
        {
            // console along the bottom (design rows 690..941)
            var console = PlaceBottom("Console", 0, ConsoleTop, RefW, RefH - ConsoleTop);
            Art(console, "HUD_Console").raycastTarget = true;     // taps on the console never shoot

            _balance = Label(PlaceBottom("BalanceValue", 126, 826, 192, 50), CasinoText.Style.Balance, 40);
            _bet = Label(PlaceBottom("BetValue", 412, 824, 100, 44), CasinoText.Style.Balance, 32);
            _power = Label(PlaceBottom("PowerValue", 1158, 824, 94, 44), CasinoText.Style.Balance, 34);

            HotSpot(PlaceBottom("BetDown", 352, 818, 56, 56), () => GameManager.Instance?.DecreaseBet());
            HotSpot(PlaceBottom("BetUp", 512, 818, 56, 56), () => GameManager.Instance?.IncreaseBet());
            HotSpot(PlaceBottom("PowerDown", 1100, 818, 56, 56), () => SetPower(PlayerCannon.GunPower - 1));
            HotSpot(PlaceBottom("PowerUp", 1252, 818, 56, 56), () => SetPower(PlayerCannon.GunPower + 1));
            HotSpot(PlaceBottom("Weapon", 1336, 786, 98, 94), OnWeapon);
            HotSpot(PlaceBottom("Sound", 1444, 786, 98, 94), OnSound);
            HotSpot(PlaceBottom("Settings", 1552, 786, 100, 94), () => _settings.SetActive(!_settings.activeSelf));

            _soundOff = Label(PlaceBottom("SoundOff", 1444, 760, 98, 26), CasinoText.Style.Warning, 20);
            _soundOff.text = "OFF"; _soundOff.gameObject.SetActive(FishShooter.Audio.MusicPlayer.Muted);

            // SPACE BLASTER charge bar: 12 cells, filled by shots, bursts on a win
            _cells = new Image[Cells];
            for (int i = 0; i < Cells; i++)
            {
                var c = PlaceBottom("Cell" + i, 728 + i * 21.5f, 869, 16, 22);
                var img = c.gameObject.AddComponent<Image>();
                img.sprite = Cell();
                img.raycastTarget = false;
                _cells[i] = img;
            }
            ShowCharge();

            // weapon name toast above the WEAPON button
            _toast = Label(PlaceBottom("WeaponToast", 1250, 742, 300, 40), CasinoText.Style.Info, 26);
            _toast.gameObject.SetActive(false);

            // top bar: title, pause, exit (design pixels from the top)
            // Title in the top-left corner of the screen, pause and exit in the top-right corner (not inside the centred box)
            var title = Place("Title", 0, 0, 704, 77, transform); Art(title, "HUD_Title");
            title.localScale = Vector3.one * HudScale;
            title.anchoredPosition = new Vector2(12f, -10f);
            var pause = Place("Pause", 0, 0, 82, 75, transform); Art(pause, "HUD_Pause");
            pause.anchorMin = pause.anchorMax = new Vector2(1f, 1f); pause.pivot = new Vector2(1f, 1f);
            pause.localScale = Vector3.one * HudScale;
            pause.anchoredPosition = new Vector2(-12f - 192f * HudScale, -10f);
            var exit = Place("Exit", 0, 0, 184, 75, transform); Art(exit, "HUD_Exit");
            exit.anchorMin = exit.anchorMax = new Vector2(1f, 1f); exit.pivot = new Vector2(1f, 1f);
            exit.localScale = Vector3.one * HudScale;
            exit.anchoredPosition = new Vector2(-12f, -10f);
            HotSpot(pause, TogglePause);
            HotSpot(exit, OnExit);

            BuildSettings();
            BuildPicker();
            BuildPausePanel();
        }

        private static Sprite _cell;
        private static Sprite Cell()
        {
            if (_cell != null) return _cell;
            const int W = 16, H = 22;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float skew = (y - H * 0.5f) * 0.25f;             // slanted like the design's segments
                    float dx = Mathf.Min(x + skew - 1f, W - 2 - x - skew);
                    float a = Mathf.Clamp01(dx) * Mathf.Clamp01(Mathf.Min(y, H - 1 - y));
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            _cell = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            return _cell;
        }

        // ---------------- Panels ----------------

        private GameObject Panel(string name, string title, float w, float h)
        {
            var rt = Place(name, (RefW - w) / 2, (RefH - h) / 2 - 40, w, h);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = new Vector2(0, 40);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.05f, 0.14f, 0.94f);
            var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = new Color(1f, 0.78f, 0.25f); o.effectDistance = new Vector2(3, -3);
            var t = Label(Place("Title", 0, 18, w, 50, rt), CasinoText.Style.Win, 36);
            t.text = title;
            return rt.gameObject;
        }

        private void PanelButton(GameObject panel, string text, float y, float w, System.Action onTap)
        {
            var prt = (RectTransform)panel.transform;
            var rt = Place(text, (prt.sizeDelta.x - w) / 2, y, w, 56, prt);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.1f, 0.25f, 0.5f, 0.95f);
            var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.3f, 0.85f, 1f); o.effectDistance = new Vector2(2, -2);
            var b = rt.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => onTap());
            var lt = Label(Place("Label", 0, 0, w, 56, rt), CasinoText.Style.Button, 28);
            lt.text = text;
        }

        private void BuildSettings()
        {
            _settings = Panel("SettingsPanel", "SETTINGS & HOW TO PLAY", 760, 900);
            var prt = _settings.transform;
            var help = Label(Place("Help", 34, 62, 692, 620, prt), CasinoText.Style.Info, 22);
            help.alignment = TextAlignmentOptions.TopLeft;
            help.textWrappingMode = TextWrappingModes.Normal;
            help.text =
                "<color=#FFD35A><b>CONTROLS</b></color>\n" +
                "Tap a fish to aim and fire. Tapping a fish also locks on to it.\n" +
                "BET - / + : change your bet.\n" +
                "GUN POWER - / + : a brighter laser. It does not change your bet.\n" +
                "WEAPON : switch between the cannon and any blaster you have unlocked.\n" +
                "SOUND : mute or unmute the music and sound effects.\n\n" +
                "<color=#FFD35A><b>SPACE BLASTER CHARGE</b></color>\n" +
                "Every shot fills one cell. When all 12 cells are full, pick one special blaster. Catches do not empty the bar.\n\n" +
                "<color=#FFD35A><b>BLASTERS</b></color>\n" +
                "<b>CANNON</b> : the normal shot. Always available.\n" +
                "<b>FIRE BLASTER</b> : fires twice as fast. Strong against bosses.\n" +
                "<b>TARGET LOCK</b> : locks on to the fish you tapped and keeps firing at it.\n" +
                "<b>STRAIGHT LASER</b> : hold your finger down and the laser keeps firing. Best for boss fights.\n\n" +
                "Every catch is still paid by the game's rules, whichever blaster you use.";
            PanelButton(_settings, "SOUND ON / OFF", 692, 340, OnSound);
            PanelButton(_settings, CashWorldServer.Online ? "SIGN OUT" : "SIGN IN", 760, 340, () =>
            {
                if (CashWorldServer.Online) { CashWorldServer.Instance.Logout(); GameManager.Instance?.UseLocalBalance(); }
                FindAnyObjectByType<CashWorldLogin>()?.OpenSignIn();
                _settings.SetActive(false);
            });
            PanelButton(_settings, "CLOSE", 828, 220, () => _settings.SetActive(false));
            _settings.SetActive(false);
        }

        // ---------------- Special blaster picker (opens when SPACE BLASTER is full) ----------------

        private void BuildPicker()
        {
            _picker = Panel("WeaponPicker", "BLASTER CHARGED - CHOOSE ONE", 620, 420);
            var prt = _picker.transform;
            var note = Label(Place("Note", 30, 66, 560, 40, prt), CasinoText.Style.Info, 22);
            note.text = "Pick one. Your charge bar then empties.";
            PanelButton(_picker, "FIRE BLASTER", 120, 420, () => PickWeapon(PlayerCannon.Weapon.FireBlaster));
            PanelButton(_picker, "TARGET LOCK", 200, 420, () => PickWeapon(PlayerCannon.Weapon.LockOn));
            PanelButton(_picker, "STRAIGHT LASER", 280, 420, () => PickWeapon(PlayerCannon.Weapon.StraightLaser));
            _picker.SetActive(false);
        }

        private void OpenPicker()
        {
            _choosing = true;
            _picker.SetActive(true);
            GameManager.InputBlocked = true;
        }

        private void PickWeapon(PlayerCannon.Weapon w)
        {
            PlayerCannon.Unlock(w);
            FindAnyObjectByType<PlayerCannon>()?.Select(w);
            _choosing = false;
            _picker.SetActive(false);
            GameManager.InputBlocked = false;
            _charge = 0;
            SoundManager.Instance?.PlayWeaponReload(0);   // the lever releases
            ShowCharge();
            Toast("UNLOCKED: " + PlayerCannon.WeaponLabel(w));
        }

        private void BuildPausePanel()
        {
            _pausePanel = Panel("PausePanel", "PAUSED", 420, 220);
            PanelButton(_pausePanel, "RESUME", 110, 260, TogglePause);
            _pausePanel.SetActive(false);
        }

        // ---------------- Actions ----------------

        private void OnCoins(long cents) { if (_balance != null) _balance.text = GalaxyRaidRules.Money(cents).Replace("$", ""); }
        private void OnBet(int cents) { if (_bet != null) _bet.text = (cents / 100f).ToString("0.00"); }

        private void SetPower(int p)
        {
            PlayerCannon.GunPower = Mathf.Clamp(p, 1, 5);
            ShowPower();
            Toast("GUN POWER " + PlayerCannon.GunPower + "x");
        }
        private void ShowPower() { if (_power != null) _power.text = PlayerCannon.GunPower + "x"; }

        private void OnWeapon()
        {
            if (_cannon == null) _cannon = FindAnyObjectByType<PlayerCannon>();
            if (_cannon == null) return;
            _cannon.CycleWeapon();
            Toast(PlayerCannon.WeaponLabel(_cannon.CurrentWeapon));
        }

        private void OnSound()
        {
            // one switch for music and sound effects; the choice is saved
            bool muted = FishShooter.Audio.MusicPlayer.ToggleMuted();
            _soundOff.gameObject.SetActive(muted);
            Toast(muted ? "SOUND OFF" : "SOUND ON");
        }

        private void TogglePause()
        {
            bool pause = Time.timeScale > 0f;
            Time.timeScale = pause ? 0f : 1f;
            _pausePanel.SetActive(pause);
            GameManager.InputBlocked = pause;
        }

        private void OnExit()
        {
            Time.timeScale = 1f;
            if (CashWorldServer.Online) CashWorldServer.Instance.Logout();
#if UNITY_WEBGL && !UNITY_EDITOR
            Application.OpenURL("/");                // back to the CashWorld player site
#else
            Debug.Log("[CashWorld] EXIT pressed (in a web build this returns to the player site).");
            FindAnyObjectByType<CashWorldLogin>()?.OpenSignIn();
#endif
        }

        private void OnFired()
        {
            // only player taps charge the blaster; laser hold, lock-on and auto-fire do not
            if (_cannon != null && !_cannon.LastShotWasTap) return;
            // two taps per cell: the blaster fills at half the speed
            _tapsToCell = (_tapsToCell + 1) % TapsPerCell;
            if (_tapsToCell != 0) return;
            _charge = Mathf.Min(Cells, _charge + 1);
            SoundManager.Instance?.PlayChargeTick(_charge);   // each cell ticks, rising in pitch
            ShowCharge();
            if (_charge >= Cells && !_choosing) OpenPicker();   // full: choose a special blaster
        }

        private void OnCaught(FishCreature fish, long amount)
        {
            if (amount <= 0) return;
            // the astronaut fills the SPACE BLASTER charge in one go
            if (fish != null && fish.CharacterId == "Astronaut")
            {
                _charge = Cells;
                ShowCharge();
                if (!_choosing) OpenPicker();
            }
            StartCoroutine(ChargeBurst());
        }

        private IEnumerator ChargeBurst()
        {
            for (int k = 0; k < 3; k++)
            {
                foreach (var c in _cells) c.color = new Color(1f, 0.85f, 0.3f, 1f);
                yield return new WaitForSecondsRealtime(0.07f);
                foreach (var c in _cells) c.color = new Color(0.3f, 0.95f, 1f, 1f);
                yield return new WaitForSecondsRealtime(0.07f);
            }
            ShowCharge();   // catches flash the bar; they no longer empty it
        }

        private void ShowCharge()
        {
            if (_cells == null) return;
            for (int i = 0; i < _cells.Length; i++)
                _cells[i].color = i < _charge ? new Color(0.25f, 0.9f, 1f, 1f) : new Color(0.1f, 0.2f, 0.35f, 0.9f);
        }

        private void Toast(string text)
        {
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(ToastRoutine(text));
        }

        private IEnumerator ToastRoutine(string text)
        {
            _toast.gameObject.SetActive(true);
            _toast.text = text;
            float t = 0f;
            while (t < 1.4f) { t += Time.unscaledDeltaTime; _toast.alpha = Mathf.Clamp01((1.4f - t) / 0.3f); yield return null; }
            _toast.gameObject.SetActive(false);
        }

        private static void HideOldHud()
        {
            var hud = GameObject.Find("GameHUD_Canvas");
            if (hud != null)
                foreach (Transform c in hud.transform)
                    if (c.name != "ComboText") c.gameObject.SetActive(false);
            var blasters = GameObject.Find("SideBlasters");
            if (blasters != null)
            {
                var right = blasters.transform.Find("BlasterRight");
                if (right != null) right.gameObject.SetActive(false);
            }
        }
    }
}
