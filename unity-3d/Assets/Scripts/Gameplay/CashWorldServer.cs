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
    /// Not wired into PlayerCannon yet; that step needs a Play-mode test against a funded test account.
    /// </summary>
    public class CashWorldServer : MonoBehaviour
    {
        public static CashWorldServer Instance { get; private set; }

        [Tooltip("Backend base URL, no trailing slash.")]
        public string baseUrl = "https://cashworld-backend-production.up.railway.app";

        public string AccessToken { get; private set; }
        public long Points { get; private set; }
        public bool IsLoggedIn => !string.IsNullOrEmpty(AccessToken);

        [Serializable] private class LoginWallet { public double points; }
        [Serializable] private class LoginUser { public string id; public string username; public string role; }
        [Serializable] private class LoginResponse { public string accessToken; public LoginUser user; public LoginWallet wallet; }
        [Serializable] private class ShotBody { public double bet; public string shotId; }

        /// <summary>The server's answer to one shot. Amounts are whole points (1 point = $1).</summary>
        [Serializable]
        public class ShotResult
        {
            public string shotId;
            public double bet;
            public string prizeId;      // character won, or null/empty for no win
            public double points;       // total won this shot
            public double direct;       // paid right away (up to $200)
            public double queued;       // released over the next 20 seconds
            public double balance;      // wallet after the shot
            public bool duplicate;
            public string mode;
            public double playerWonToday;
            public double playerDailyCap;
            public double queueSeconds;
            public string error;        // set when the server refused the shot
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
                Points = res.wallet != null ? (long)res.wallet.points : 0;
                done?.Invoke(true, res.user != null ? res.user.username : username);
            }
        }

        [Serializable] private class LoginBody { public string username; public string password; }

        /// <summary>Asks the server to decide one shot. The bet is debited and any win credited before the callback runs.</summary>
        public void Shot(int bet, string shotId, Action<ShotResult> done)
        {
            StartCoroutine(ShotRoutine(bet, shotId, done));
        }

        private IEnumerator ShotRoutine(int bet, string shotId, Action<ShotResult> done)
        {
            if (!IsLoggedIn)
            {
                done?.Invoke(new ShotResult { shotId = shotId, error = "Not signed in." });
                yield break;
            }
            string json = JsonUtility.ToJson(new ShotBody { bet = bet, shotId = shotId });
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
                if (res.error == null && res.balance >= 0) Points = (long)res.balance;
                done?.Invoke(res);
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
