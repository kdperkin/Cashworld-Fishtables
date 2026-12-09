using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// ============================================================
//  CashWorld — CashWorldApi.cs
//  The one place your Unity game talks to the backend.
//  Put it on a GameObject in your first scene (it survives scene
//  loads). Every call is asynchronous and returns through
//  callbacks on Unity's main thread, so you can touch GameObjects
//  directly inside them.
//
//    CashWorldApi.I.Login("alice", "pw", user => ..., err => ...);
//    CashWorldApi.I.GetTables(tables => ..., err => ...);
//
//  Access tokens expire every 15 minutes; this class refreshes
//  them automatically and retries the request once.
// ============================================================

namespace CashWorld.Net
{
    public class CashWorldApi : MonoBehaviour
    {
        public static CashWorldApi I { get; private set; }

        [Tooltip("Your Railway backend address, no trailing slash")]
        public string baseUrl = "https://cashworld-backend-production.up.railway.app";
        [Tooltip("Seconds before a request gives up")]
        public int timeoutSeconds = 10;
        [Tooltip("Remember the player between launches (stores the refresh token in PlayerPrefs)")]
        public bool rememberLogin = true;

        public UserInfo User { get; private set; }
        public bool IsLoggedIn => !string.IsNullOrEmpty(accessToken);
        public event Action<UserInfo> OnLoggedIn;
        public event Action OnLoggedOut;

        string accessToken;
        string refreshToken;
        bool refreshing;
        const string RefreshKey = "cw_refresh_token";

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            DontDestroyOnLoad(gameObject);
            if (rememberLogin) refreshToken = PlayerPrefs.GetString(RefreshKey, null);
        }

        // ── Auth ─────────────────────────────────────────────
        public void Login(string username, string password, Action<UserInfo> ok, Action<ApiError> fail)
        {
            StartCoroutine(Send<LoginResponse>("POST", "/api/auth/login", new LoginRequest { username = username, password = password }, r =>
            {
                SetTokens(r.accessToken, r.refreshToken);
                User = r.user;
                OnLoggedIn?.Invoke(User);
                ok?.Invoke(User);
            }, fail, auth: false));
        }

        /// <summary>Signs back in with the saved refresh token (call on startup). Fails if none is saved.</summary>
        public void ResumeSession(Action ok, Action<ApiError> fail)
        {
            if (string.IsNullOrEmpty(refreshToken)) { fail?.Invoke(new ApiError { error = "NO_SESSION", message = "Please sign in." }); return; }
            StartCoroutine(RefreshThen(() => ok?.Invoke(), fail));
        }

        public void Logout()
        {
            accessToken = null; refreshToken = null; User = null;
            PlayerPrefs.DeleteKey(RefreshKey);
            OnLoggedOut?.Invoke();
        }

        void SetTokens(string access, string refresh)
        {
            accessToken = access;
            if (!string.IsNullOrEmpty(refresh)) refreshToken = refresh;
            if (rememberLogin && !string.IsNullOrEmpty(refreshToken)) { PlayerPrefs.SetString(RefreshKey, refreshToken); PlayerPrefs.Save(); }
        }

        // ── Game endpoints ───────────────────────────────────
        public void GetTables(Action<TableInfo[]> ok, Action<ApiError> fail) =>
            StartCoroutine(Send<TablesResponse>("GET", "/api/fish/tables", null, r => ok?.Invoke(r.tables), fail));

        public void GetTable(string tableId, Action<TableInfo> ok, Action<ApiError> fail) =>
            StartCoroutine(Send<TableResponse>("GET", $"/api/fish/tables/{UnityWebRequest.EscapeURL(tableId)}", null, r => ok?.Invoke(r.table), fail));

        /// <summary>Report one bullet hitting one fish. The server decides the bet, the odds and the payout.</summary>
        public void Hit(string tableId, HitRequest hit, Action<HitResult> ok, Action<ApiError> fail) =>
            StartCoroutine(Send("POST", $"/api/fish/tables/{UnityWebRequest.EscapeURL(tableId)}/hit", hit, ok, fail));

        public void GetMe(Action<PlayerSummary> ok, Action<ApiError> fail) =>
            StartCoroutine(Send("GET", "/api/fish/me", null, ok, fail));

        public void GetRewards(Action<Reward[]> ok, Action<ApiError> fail) =>
            StartCoroutine(Send<RewardsResponse>("GET", "/api/fish/rewards", null, r => ok?.Invoke(r.rewards), fail));

        public void Redeem(string rewardId, string note, Action<RedeemResult> ok, Action<ApiError> fail) =>
            StartCoroutine(Send("POST", "/api/fish/rewards/redeem", new RedeemRequest { rewardId = rewardId, note = note }, ok, fail));

        public void GetMyRedemptions(Action<Redemption[]> ok, Action<ApiError> fail) =>
            StartCoroutine(Send<RedemptionsResponse>("GET", "/api/fish/rewards/mine", null, r => ok?.Invoke(r.redemptions), fail));

        // ── Plumbing ─────────────────────────────────────────
        IEnumerator Send<T>(string method, string path, object body, Action<T> ok, Action<ApiError> fail, bool auth = true, bool retried = false)
        {
            using (var req = Build(method, path, body, auth))
            {
                yield return req.SendWebRequest();

                if (req.responseCode == 401 && auth && !retried && !string.IsNullOrEmpty(refreshToken))
                {
                    bool refreshed = false; ApiError refreshErr = null;
                    yield return RefreshThen(() => refreshed = true, e => refreshErr = e);
                    if (refreshed) { yield return Send(method, path, body, ok, fail, auth, true); yield break; }
                    fail?.Invoke(refreshErr); yield break;
                }

                if (req.result == UnityWebRequest.Result.Success)
                {
                    T data;
                    try { data = JsonUtility.FromJson<T>(req.downloadHandler.text); }
                    catch (Exception e) { fail?.Invoke(new ApiError { error = "BAD_RESPONSE", message = e.Message, status = (int)req.responseCode }); yield break; }
                    ok?.Invoke(data);
                }
                else
                {
                    fail?.Invoke(ParseError(req));
                }
            }
        }

        IEnumerator RefreshThen(Action ok, Action<ApiError> fail)
        {
            while (refreshing) yield return null;   // another request is already refreshing
            refreshing = true;
            using (var req = Build("POST", "/api/auth/refresh", new RefreshRequest { refreshToken = refreshToken }, auth: false))
            {
                yield return req.SendWebRequest();
                refreshing = false;
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var r = JsonUtility.FromJson<RefreshResponse>(req.downloadHandler.text);
                    SetTokens(r.accessToken, r.refreshToken);
                    ok?.Invoke();
                }
                else
                {
                    Logout();
                    fail?.Invoke(new ApiError { error = "SESSION_EXPIRED", message = "Your session expired. Please sign in again.", status = (int)req.responseCode });
                }
            }
        }

        UnityWebRequest Build(string method, string path, object body, bool auth)
        {
            var req = new UnityWebRequest(baseUrl + path, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = timeoutSeconds };
            if (body != null)
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            if (auth && !string.IsNullOrEmpty(accessToken)) req.SetRequestHeader("Authorization", "Bearer " + accessToken);
            return req;
        }

        static ApiError ParseError(UnityWebRequest req)
        {
            if (req.result == UnityWebRequest.Result.ConnectionError)
                return new ApiError { error = "NETWORK", message = "Can't reach the server. Check your connection.", status = 0 };
            ApiError e = null;
            try { e = JsonUtility.FromJson<ApiError>(req.downloadHandler.text); } catch { }
            if (e == null) e = new ApiError();
            if (string.IsNullOrEmpty(e.error)) e.error = "HTTP_" + req.responseCode;
            if (string.IsNullOrEmpty(e.message)) e.message = req.error ?? "Request failed.";
            e.status = (int)req.responseCode;
            return e;
        }
    }
}
