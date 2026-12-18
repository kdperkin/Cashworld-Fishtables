using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Simple sign-in screen shown at start. Signed in: the server holds the balance and decides every shot.
    /// "Play offline (test)" keeps the local test balance, as before.
    /// </summary>
    public class CashWorldLogin : MonoBehaviour
    {
        private string _user = "";
        private string _pass = "";
        private string _message = "";
        private bool _busy;
        private bool _visible = true;
        private bool _offline;
        private GUIStyle _box, _label, _field, _button, _small;

        private void Update()
        {
            GameManager.InputBlocked = _visible;
        }

        /// <summary>Shows the small corner status (off: the dashboard's SETTINGS has sign in / out).</summary>
        public static bool ShowCorner = false;
        /// <summary>Opens the sign-in box (from SETTINGS).</summary>
        public void OpenSignIn() { _visible = true; _message = ""; }

        /// <summary>Same as pressing "Play offline (test balance)". Used by the demo autopilot.</summary>
        public void PlayOffline() { _offline = true; _visible = false; _message = ""; }

        private void Styles()
        {
            if (_box != null) return;
            float s = Mathf.Max(1f, Screen.height / 720f);
            _box = new GUIStyle(GUI.skin.box) { fontSize = Mathf.RoundToInt(22 * s), alignment = TextAnchor.UpperCenter };
            _label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(16 * s) };
            _field = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(18 * s) };
            _button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(18 * s) };
            _small = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(14 * s), wordWrap = true };
        }

        private void OnGUI()
        {
            Styles();
            float s = Mathf.Max(1f, Screen.height / 720f);

            if (!_visible)
            {
                if (!ShowCorner) return;
                // Small corner status with a sign-out / sign-in button
                string status = CashWorldServer.Online ? "Signed in (server)" : "Offline test";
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

            float w = 420 * s, h = 330 * s;
            var r = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            GUI.Box(r, "CASHWORLD SIGN IN", _box);
            GUILayout.BeginArea(new Rect(r.x + 24 * s, r.y + 50 * s, w - 48 * s, h - 60 * s));
            GUILayout.Label("Username", _label);
            _user = GUILayout.TextField(_user, 40, _field);
            GUILayout.Space(6 * s);
            GUILayout.Label("Password", _label);
            _pass = GUILayout.PasswordField(_pass, '*', 64, _field);
            GUILayout.Space(10 * s);
            GUI.enabled = !_busy;
            if (GUILayout.Button(_busy ? "Signing in..." : "Sign in", _button)) SignIn();
            if (GUILayout.Button("Play offline (test balance)", _button))
            {
                _offline = true; _visible = false;
                GameManager.Instance?.UseLocalBalance();
            }
            GUI.enabled = true;
            if (!string.IsNullOrEmpty(_message)) GUILayout.Label(_message, _small);
            GUILayout.EndArea();

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return && !_busy) SignIn();
        }

        private void SignIn()
        {
            var server = CashWorldServer.Instance ?? FindFirstObjectByType<CashWorldServer>();
            if (server == null) { _message = "Server client missing."; return; }
            if (_user.Trim().Length == 0 || _pass.Length == 0) { _message = "Enter your username and password."; return; }
            _busy = true; _message = "";
            server.Login(_user.Trim(), _pass, (ok, info) =>
            {
                _busy = false;
                if (!ok) { _message = info; return; }
                _pass = "";
                _visible = false;
                GameManager.Instance?.UseServerBalance(CashWorldServer.Instance.Points * 100);
                Debug.Log($"[CashWorld] Signed in as {info}. Balance {CashWorldServer.Instance.Points} points.");
            });
        }
    }
}
