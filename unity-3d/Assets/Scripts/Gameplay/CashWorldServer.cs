using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Talks to the CashWorld backend for real-money play. The server decides every shot and holds the balance.
    /// Routes: POST /api/auth/login, POST /api/galaxy/shot (see cashworld-backend/src/routes/galaxy.js).
    /// Created automatically at start, together with the sign-in screen (CashWorldLogin).
    /// While a player is signed in, the cannon sends every shot here (see PlayerCannon.FireShot).
    /// </summary>
    public class CashWorldServer : MonoBehaviour
    {
        public static CashWorldServer Instance { get; private set; }

        /// <summary>True while a player is signed in: the server holds the balance and decides every shot.</summary>
        public static bool Online => Instance != null && Instance.IsLoggedIn;

        /// <summary>Session token handed to the WebGL build by the arcade page (...index.html?token=...). Null when the game is opened directly.</summary>
        public static string PendingToken { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Instance != null) return;
            PendingToken = ReadUrlToken();   // the arcade page passes the signed-in player's session, so the game skips its own login
            var go = new GameObject("CashWorldServer");
            DontDestroyOnLoad(go);
            go.AddComponent<CashWorldServer>();
            go.AddComponent<CashWorldLogin>();
        }

        private static string ReadUrlToken()
        {
            string url = Application.absoluteURL;
            if (string.IsNullOrEmpty(url)) return null;
            int i = url.IndexOf("token=", StringComparison.Ordinal);
            if (i < 0) return null;
            i += 6;
            int j = url.IndexOf('&', i);
            string t = j < 0 ? url.Substring(i) : url.Substring(i, j - i);
            return UnityWebRequest.UnEscapeURL(t);
        }

        /// <summary>Fires with the latest wallet balance in cents, every few seconds while signed in.
        /// Redeems made on the website show up here, so the in-game balance follows the redeem.</summary>
        public static event Action<long> BalanceUpdated;

        [Serializable] private class MeResponse { public double balance; }

        // Editor sessions can keep static values between Play runs; start every run with no instance.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearStaticInstance() { Instance = null; }

        private void Start()
        {
            if (Instance == null) Instance = this;   // covers a scene copy whose Awake did not claim it
            StartCoroutine(BootFlow());
        }

        /// <summary>
        /// If the arcade page handed us a session token, sign in with it from the account database (balance and all) and
        /// skip the sign-in card. If there's no token, or it's no longer valid, fall back to the manual sign-in card.
        /// </summary>
        private IEnumerator BootFlow()
        {
            if (!string.IsNullOrEmpty(PendingToken))
            {
                bool ok = false;
                yield return StartCoroutine(TokenSignInRoutine(PendingToken, r => ok = r));
                if (ok) GameManager.Instance?.UseServerBalance(BalanceCents);
                else (FindAnyObjectByType<CashWorldLogin>())?.OpenSignIn();
            }
            StartCoroutine(BalancePoll());
        }

        /// <summary>Signs in using the session token the arcade already issued, instead of a username and password.</summary>
        private IEnumerator TokenSignInRoutine(string token, Action<bool> done)
        {
            AccessToken = token;
            using (var req = UnityWebRequest.Get(baseUrl + "/api/cashier/me"))
            {
                req.SetRequestHeader("Authorization", "Bearer " + token);
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { Logout(); done?.Invoke(false); yield break; }
                var me = JsonUtility.FromJson<MeResponse>(req.downloadHandler.text);
                SetBalance(me != null && me.balance >= 0 ? me.balance : 0);
            }
            BalanceUpdated?.Invoke(BalanceCents);
            done?.Invoke(true);
        }

        [Serializable] private class ConfigResponse { public double payScale = 1; }

        /// <summary>Asks what big characters pay right now, so their tags are right before the first shot.</summary>
        private IEnumerator PayScaleRoutine()
        {
            using (var req = UnityWebRequest.Get(baseUrl + "/api/galaxy/config"))
            {
                req.SetRequestHeader("Authorization", "Bearer " + AccessToken);
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) yield break;
                var c = JsonUtility.FromJson<ConfigResponse>(req.downloadHandler.text);
                if (c != null && c.payScale > 0) GalaxyRaidRules.ServerPayScale = Mathf.Clamp01((float)c.payScale);
            }
        }

        private IEnumerator BalancePoll()
        {
            var wait = new WaitForSeconds(5f);
            float nextPay = 0f;
            while (true)
            {
                yield return wait;
                if (!IsLoggedIn) { nextPay = 0f; continue; }
                if (Time.unscaledTime >= nextPay) { nextPay = Time.unscaledTime + 30f; yield return StartCoroutine(PayScaleRoutine()); }
                using (var req = UnityWebRequest.Get(baseUrl + "/api/cashier/me"))
                {
                    req.SetRequestHeader("Authorization", "Bearer " + AccessToken);
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success) continue;
                    var me = JsonUtility.FromJson<MeResponse>(req.downloadHandler.text);
                    if (me == null || me.balance < 0) continue;
                    SetBalance(me.balance);
                    BalanceUpdated?.Invoke(BalanceCents);
                }
            }
        }

        /// <summary>Signs out and returns to the local test balance.</summary>
        public void Logout()
        {
            AccessToken = null;
            SetBalance(0);
        }

        [Tooltip("Backend base URL, no trailing slash.")]
        public string baseUrl = "https://cashworld-backend-production.up.railway.app";

        public string AccessToken { get; private set; }
        /// <summary>The wallet in whole dollars (for simple checks). BalanceCents has the exact amount.</summary>
        public long Points => BalanceCents / 100;
        public long BalanceCents { get; private set; }
        private void SetBalance(double dollars) => BalanceCents = (long)Math.Round(dollars * 100.0);
        public bool IsLoggedIn => !string.IsNullOrEmpty(AccessToken);

        [Serializable] private class LoginWallet { public double points; }
        [Serializable] private class LoginUser { public string id; public string username; public string role; }
        [Serializable] private class LoginResponse { public string accessToken; public LoginUser user; public LoginWallet wallet; }
        [Serializable] private class ShotBody { public double bet; public string shotId; public string boss; public string skill; public string target; }

        /// <summary>The server's answer to one shot. Amounts are whole points (1 point = $1).</summary>
        [Serializable]
        public class ShotResult
        {
            public string shotId;
            public double bet;
            public string prizeId;      // character won, or null/empty for no win
            public string targetId;     // the character this shot was rolled against (target-based catch), or null/empty
            public double points;       // total won this shot
            public double direct;       // paid right away (up to $200)
            public double queued;       // released over the next 20 seconds
            public double balance;      // wallet after the shot
            public bool duplicate;
            public double awaken;
            public string mode;
            public double payScale = 1;  // share of their full prize big characters pay right now (the pace)
            public double playerWonToday;
            public double playerDailyCap;
            public double queueSeconds;
            public string error;        // set when the server refused the shot
            public JackpotWin[] jackpots;   // jackpot pots this shot won (usually none)
        }

        /// <summary>One jackpot pot won by a shot. amount is whole points (1 point = $1).</summary>
        [Serializable]
        public class JackpotWin
        {
            public string tier;         // mini, minor, major, grand
            public double amount;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        /// <summary>Signs a player in. The password is sent over HTTPS and never stored.</summary>
        public void Login(string username, string password, Action<bool, string> done)
        {
            StartCoroutine(LoginRoutine(username, password, done));
        }

        private IEnumerator LoginRoutine(string username, string password, Action<bool, string> done)
        {
            string json = JsonUtility.ToJson(new LoginBody { username = username, password = password });
            using (var req = Post("/api/auth/login", json, null))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    done?.Invoke(false, ErrorText(req));
                    yield break;
                }
                var res = JsonUtility.FromJson<LoginResponse>(req.downloadHandler.text);
                if (res == null || string.IsNullOrEmpty(res.accessToken))
                {
                    done?.Invoke(false, "Login failed.");
                    yield break;
                }
                AccessToken = res.accessToken;
                SetBalance(res.wallet != null ? res.wallet.points : 0);
                done?.Invoke(true, res.user != null ? res.user.username : username);
            }
        }

        [Serializable] private class LoginBody { public string username; public string password; }

        /// <summary>Asks the server to decide one shot. The bet is debited and any win credited before the callback runs.</summary>
        public void Shot(double bet, string shotId, Action<ShotResult> done) => Shot(bet, shotId, null, done);

        /// <summary>boss = id of the level boss on screen (or null). It decides which characters can win, not how much a shot returns.</summary>
        public void Shot(double bet, string shotId, string boss, Action<ShotResult> done) => Shot(bet, shotId, boss, null, done);

        /// <summary>skill = "laser" or "bomb" for a skill volley (costs bet x targets), or null for a plain shot.</summary>
        public void Shot(double bet, string shotId, string boss, string skill, Action<ShotResult> done) => Shot(bet, shotId, boss, skill, null, done);

        /// <summary>target = id of the character the player shot (or null). The server rolls the catch against that character.</summary>
        public void Shot(double bet, string shotId, string boss, string skill, string target, Action<ShotResult> done)
        {
            StartCoroutine(ShotRoutine(bet, shotId, boss, skill, target, done));
        }

        private IEnumerator ShotRoutine(double bet, string shotId, string boss, string skill, string target, Action<ShotResult> done)
        {
            if (!IsLoggedIn)
            {
                done?.Invoke(new ShotResult { shotId = shotId, error = "Not signed in." });
                yield break;
            }
            string json = JsonUtility.ToJson(new ShotBody { bet = bet, shotId = shotId, boss = boss ?? "", skill = skill ?? "", target = target ?? "" });
            using (var req = Post("/api/galaxy/shot", json, AccessToken))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    done?.Invoke(new ShotResult { shotId = shotId, error = ErrorText(req) });
                    yield break;
                }
                var res = JsonUtility.FromJson<ShotResult>(req.downloadHandler.text);
                if (res == null) res = new ShotResult { shotId = shotId, error = "Bad response." };
                if (res.error == null && res.balance >= 0) SetBalance(res.balance);
                if (res.error == null && !res.duplicate && res.payScale > 0) GalaxyRaidRules.ServerPayScale = Mathf.Clamp01((float)res.payScale);
                done?.Invoke(res);
            }
        }

        // ---------------- Add money (cashier load requests) ----------------
        // The player pays by Cash App / PayPal / Venmo / Apple Pay, then files a load request here.
        // Points are added only when the owner approves it in the admin (POST /api/admin/cashier/loads/:id/complete).

        [Serializable] public class LoadOption { public string key; public string name; public string handle; public string mode; public bool available; }
        [Serializable] private class LoadOptionsBody { public LoadOption[] options; }
        [Serializable] private class LoadBody { public int amount; public string method; public string senderHandle; public string game = "galaxy-raid"; }
        /// <summary>Cash App: cashtag, cashtagUrl, note. PayPal: approveUrl.</summary>
        [Serializable] public class PayOrder { public string cashtag; public string cashtagUrl; public string note; public string approveUrl; }

        public void LoadOptions(Action<LoadOption[], string> done) => StartCoroutine(LoadOptionsRoutine(done));

        private IEnumerator LoadOptionsRoutine(Action<LoadOption[], string> done)
        {
            if (!IsLoggedIn) { done?.Invoke(null, "Sign in to add money."); yield break; }
            using (var req = UnityWebRequest.Get(baseUrl + "/api/cashier/load-options?checkout=1"))
            {
                req.SetRequestHeader("Authorization", "Bearer " + AccessToken);
                req.timeout = 10;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { done?.Invoke(null, ErrorText(req)); yield break; }
                var body = JsonUtility.FromJson<LoadOptionsBody>(req.downloadHandler.text);
                done?.Invoke(body?.options ?? new LoadOption[0], null);
            }
        }

        /// <summary>Files a load request. done(error) gets null when the request was sent.</summary>
        public void RequestLoad(int amount, string method, string senderHandle, Action<string> done) =>
            StartCoroutine(RequestLoadRoutine(amount, method, senderHandle, done));

        private IEnumerator RequestLoadRoutine(int amount, string method, string senderHandle, Action<string> done)
        {
            if (!IsLoggedIn) { done?.Invoke("Sign in to add money."); yield break; }
            string json = JsonUtility.ToJson(new LoadBody { amount = amount, method = method, senderHandle = senderHandle });
            using (var req = Post("/api/cashier/load", json, AccessToken))
            {
                yield return req.SendWebRequest();
                done?.Invoke(req.result == UnityWebRequest.Result.Success ? null : ErrorText(req));
            }
        }

        /// <summary>Starts a Cash App order or a PayPal checkout. done(order, error).</summary>
        public void StartPayOrder(int amount, bool paypal, Action<PayOrder, string> done) => StartCoroutine(PayOrderRoutine(amount, paypal, done));

        private IEnumerator PayOrderRoutine(int amount, bool paypal, Action<PayOrder, string> done)
        {
            if (!IsLoggedIn) { done?.Invoke(null, "Sign in to add money."); yield break; }
            string json = JsonUtility.ToJson(new LoadBody { amount = amount });
            using (var req = Post(paypal ? "/api/cashier/paypal/order" : "/api/cashier/cashapp/order", json, AccessToken))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { done?.Invoke(null, ErrorText(req)); yield break; }
                done?.Invoke(JsonUtility.FromJson<PayOrder>(req.downloadHandler.text), null);
            }
        }

        private UnityWebRequest Post(string path, string json, string token)
        {
            var req = new UnityWebRequest(baseUrl + path, "POST");
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            if (!string.IsNullOrEmpty(token)) req.SetRequestHeader("Authorization", "Bearer " + token);
            req.timeout = 10;
            return req;
        }

        private static string ErrorText(UnityWebRequest req)
        {
            // The server's error body has a "message" field when it refuses a request.
            string body = req.downloadHandler != null ? req.downloadHandler.text : null;
            if (!string.IsNullOrEmpty(body) && body.Contains("\"message\""))
            {
                var err = JsonUtility.FromJson<ErrorBody>(body);
                if (err != null && !string.IsNullOrEmpty(err.message)) return err.message;
            }
            return "Connection problem. Check your internet and try again.";
        }

        [Serializable] private class ErrorBody { public string error; public string message; }
    }
}
