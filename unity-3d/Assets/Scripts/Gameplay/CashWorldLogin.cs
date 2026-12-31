using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Simple sign-in screen shown at start. Signed in: the server holds the balance and decides every shot.
    /// Players must sign in: there is no offline test balance. (The editor demo autopilot uses PlayOffline.)
    /// </summary>
    public class CashWorldLogin : MonoBehaviour
    {
        private string _user = "";
        private string _pass = "";
        private string _message = "";
        private bool _busy;
        private bool _visible = true;
        private GUIStyle _box, _title, _label, _field, _button, _small;
        private int _styleHeight;

        private void Awake()
        {
            // When the arcade page hands the game a session token, the card never shows — the server auto-signs-in.
            _visible = string.IsNullOrEmpty(CashWorldServer.PendingToken);
        }

        private void Update()
        {
            GameManager.InputBlocked = _visible;
        }

        /// <summary>Shows the small corner status (off: the dashboard's SETTINGS has sign in / out).</summary>
        public static bool ShowCorner = false;
        /// <summary>Opens the sign-in box (from SETTINGS).</summary>
        public void OpenSignIn() { _visible = true; _message = ""; }

        /// <summary>Editor demo autopilot only: closes the sign-in box and gives a practice balance.</summary>
        public void PlayOffline() { _visible = false; _message = ""; GameManager.Instance?.UseDemoBalance(); }

        private static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c); t.Apply(); return t;
        }

        // Scale: big enough to read and tap on a phone, never tiny on a laptop
        private static float Scale() => Mathf.Max(1f, Mathf.Min(Screen.height / 620f, Screen.width / 1000f));

        private void Styles()
        {
            if (_box != null && _styleHeight == Screen.height) return;
            _styleHeight = Screen.height;
            float s = Scale();
            var white = new Color(0.95f, 0.97f, 1f);
            var gold = new Color(0.91f, 0.73f, 0.31f);
            _box = new GUIStyle(GUI.skin.box) { normal = { background = Tex(new Color(0.02f, 0.045f, 0.085f, 0.96f)) } };
            _title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(26 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = gold } };
            _label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15 * s), fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.62f, 0.97f, 0.98f) } };
            _field = new GUIStyle(GUI.skin.textField)
            {
                fontSize = Mathf.RoundToInt(22 * s), alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(Mathf.RoundToInt(16 * s), Mathf.RoundToInt(16 * s), 0, 0),
                normal = { background = Tex(new Color(0.05f, 0.1f, 0.18f)), textColor = white },
                focused = { background = Tex(new Color(0.07f, 0.14f, 0.24f)), textColor = white },
                hover = { background = Tex(new Color(0.06f, 0.12f, 0.21f)), textColor = white },
            };
            _button = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(22 * s), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                normal = { background = Tex(gold), textColor = new Color(0.1f, 0.07f, 0.02f) },
                hover = { background = Tex(new Color(1f, 0.84f, 0.42f)), textColor = new Color(0.1f, 0.07f, 0.02f) },
                active = { background = Tex(new Color(0.79f, 0.56f, 0.16f)), textColor = new Color(0.1f, 0.07f, 0.02f) },
            };
            _small = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(15 * s), wordWrap = true, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1f, 0.51f, 0.57f) } };
        }

        private void OnGUI()
        {
            Styles();
            float s = Scale();

            if (!_visible)
            {
                if (!ShowCorner) return;
                // Small corner status with a sign-out / sign-in button
                string status = CashWorldServer.Online ? "Signed in (server)" : "Not signed in";
                GUILayout.BeginArea(new Rect(Screen.width - 230 * s, 8 * s, 220 * s, 70 * s));
                GUILayout.Label(status, _small);
                if (GUILayout.Button(CashWorldServer.Online ? "Sign out" : "Sign in", _small))
                {
                    if (CashWorldServer.Online) { CashWorldServer.Instance.Logout(); GameManager.Instance?.UseLocalBalance(); }
                    _visible = true; _message = "";
                }
                GUILayout.EndArea();
                return;
            }

            // Big, phone-friendly sign-in card: wide fields and a tall gold button
            float fieldH = 58 * s, gap = 10 * s, pad = 28 * s;
            float w = Mathf.Min(Screen.width * 0.9f, 560 * s);
            float h = pad + 44 * s + (22 * s + fieldH) * 2 + gap * 3 + 62 * s + 30 * s + pad;
            h = Mathf.Min(h, Screen.height * 0.96f);
            var r = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            GUI.Box(r, GUIContent.none, _box);
            GUILayout.BeginArea(new Rect(r.x + pad, r.y + pad * 0.7f, w - pad * 2, h - pad));
            GUILayout.Label("CASHWORLD SIGN IN", _title, GUILayout.Height(44 * s));
            GUILayout.Label("USERNAME", _label, GUILayout.Height(22 * s));
            _user = GUILayout.TextField(_user, 40, _field, GUILayout.Height(fieldH));
            GUILayout.Space(gap);
            GUILayout.Label("PASSWORD", _label, GUILayout.Height(22 * s));
            _pass = GUILayout.PasswordField(_pass, '*', 64, _field, GUILayout.Height(fieldH));
            GUILayout.Space(gap * 1.6f);
            GUI.enabled = !_busy;
            if (GUILayout.Button(_busy ? "SIGNING IN..." : "SIGN IN", _button, GUILayout.Height(62 * s))) SignIn();
            GUI.enabled = true;
            if (!string.IsNullOrEmpty(_message)) GUILayout.Label(_message, _small, GUILayout.Height(30 * s));
            GUILayout.EndArea();

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return && !_busy) SignIn();
        }

        private void SignIn()
        {
            var server = CashWorldServer.Instance ?? FindAnyObjectByType<CashWorldServer>();
            if (server == null) { _message = "Server client missing."; return; }
            if (_user.Trim().Length == 0 || _pass.Length == 0) { _message = "Enter your username and password."; return; }
            _busy = true; _message = "";
            server.Login(_user.Trim(), _pass, (ok, info) =>
            {
                _busy = false;
                if (!ok) { _message = info; return; }
                _pass = "";
                _visible = false;
                GameManager.Instance?.UseServerBalance(CashWorldServer.Instance.BalanceCents);
                Debug.Log($"[CashWorld] Signed in as {info}. Balance {GalaxyRaidRules.Money(CashWorldServer.Instance.BalanceCents)}.");
            });
        }
    }
}
