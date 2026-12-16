using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Reads the live pacing switch from Supabase (table game_settings, key 'pace') when the game starts.
    /// If the server can't be reached, or the answer can't be read, pacing stays ON.
    /// Set by the admin dashboard. Test runs use PayoutLimits.TestIgnorePacing instead.
    /// </summary>
    public static class PacingSettings
    {
        // Public client key. Row Level Security allows this key to read only the 'pace' row.
        private const string SupabaseUrl = "https://isrmkqpjjrtejondytfz.supabase.co";
        private const string PublishableKey = "sb_publishable_jP9cZgDSzShGckzqEz9sTQ_VbGq4UuD";
        private const int TimeoutSeconds = 5;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start()
        {
            var go = new GameObject("PacingSettingsLoader");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Loader>().StartCoroutine(Fetch());
            // The loader is a MonoBehaviour only so it can run the web request coroutine.
        }

        private static IEnumerator Fetch()
        {
            // Pacing stays on until the answer arrives.
            string url = SupabaseUrl + "/rest/v1/game_settings?key=eq.pace&select=value";
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = TimeoutSeconds;
                req.SetRequestHeader("apikey", PublishableKey);
                req.SetRequestHeader("Authorization", "Bearer " + PublishableKey);
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[Pacing] Server not reachable; pacing stays ON. " + req.error);
                    yield break;
                }

                string body = req.downloadHandler.text ?? "";
                if (body.Contains("\"enabled\":false") || body.Contains("\"enabled\": false"))
                {
                    PayoutLimits.ServerPacingEnabled = false;
                    Debug.Log("[Pacing] Server switch is OFF.");
                }
                else if (body.Contains("\"enabled\":true") || body.Contains("\"enabled\": true"))
                {
                    PayoutLimits.ServerPacingEnabled = true;
                    Debug.Log("[Pacing] Server switch is ON.");
                }
                else
                {
                    Debug.LogWarning("[Pacing] Unexpected reply; pacing stays ON. " + body);
                }
            }
        }

        private class Loader : MonoBehaviour { }
    }
}
