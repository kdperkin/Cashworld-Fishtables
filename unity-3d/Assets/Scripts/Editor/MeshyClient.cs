#if UNITY_EDITOR
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace FishShooter.EditorTools
{
    /// <summary>
    /// Small Meshy API helper for the editor. The API key lives only in this Mac's Unity settings (EditorPrefs key
    /// "CashWorld.MeshyKey"), never in the project or on GitHub. Calls block for a short time; long jobs are polled.
    /// </summary>
    public static class MeshyClient
    {
        public const string Base = "https://api.meshy.ai/openapi";
        const string KeyPref = "CashWorld.MeshyKey";

        public static bool HasKey => !string.IsNullOrEmpty(EditorPrefs.GetString(KeyPref, ""));

        [System.Serializable] public class ImageTask { public string id; public string status; public int progress; public string[] image_urls; }
        [System.Serializable] public class Balance { public int balance; public int monthly_credits; public int permanent_credits; }

        public static string Send(string method, string path, string json, out long code, float timeout = 25f)
        {
            var req = new UnityWebRequest { url = path.StartsWith("http") ? path : Base + path, method = method };
            if (json != null) { req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)); req.SetRequestHeader("Content-Type", "application/json"); }
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Authorization", "Bearer " + EditorPrefs.GetString(KeyPref, ""));
            var op = req.SendWebRequest();
            double start = EditorApplication.timeSinceStartup;
            while (!op.isDone && EditorApplication.timeSinceStartup - start < timeout) System.Threading.Thread.Sleep(50);
            code = req.responseCode;
            return req.downloadHandler.text;
        }

        public static Balance GetBalance() => JsonUtility.FromJson<Balance>(Send("GET", "/v1/balance", null, out _));

        /// <summary>Starts a Text to Image job (nano-banana is the cheapest model). Returns the task id.</summary>
        public static string StartImage(string prompt, string aspect = "16:9", string model = "nano-banana")
        {
            string json = "{\"ai_model\":\"" + model + "\",\"aspect_ratio\":\"" + aspect + "\",\"prompt\":\"" +
                          prompt.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"}";
            var text = Send("POST", "/v1/text-to-image", json, out var code);
            if (code != 200 && code != 202) { Debug.LogError("[Meshy] " + code + " " + text); return null; }
            int a = text.IndexOf("\"result\":\"") + 10;
            return text.Substring(a, text.IndexOf('"', a) - a);
        }

        public static ImageTask GetImage(string id) => JsonUtility.FromJson<ImageTask>(Send("GET", "/v1/text-to-image/" + id, null, out _));

        /// <summary>Downloads a finished image into the project and imports it as a backdrop texture.</summary>
        public static Texture2D SaveImage(string url, string assetPath)
        {
            var req = UnityWebRequest.Get(url);
            var op = req.SendWebRequest();
            double start = EditorApplication.timeSinceStartup;
            while (!op.isDone && EditorApplication.timeSinceStartup - start < 60) System.Threading.Thread.Sleep(50);
            if (req.result != UnityWebRequest.Result.Success) { Debug.LogError("[Meshy] download failed " + req.error); return null; }
            var dir = System.IO.Path.GetDirectoryName(assetPath);
            if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(assetPath, req.downloadHandler.data);
            AssetDatabase.ImportAsset(assetPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            imp.textureType = TextureImporterType.Default;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = true;
            imp.maxTextureSize = 4096;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        [MenuItem("CashWorld/Meshy/Show Credit Balance")]
        static void ShowBalance()
        {
            if (!HasKey) { Debug.LogWarning("[Meshy] No API key saved on this Mac."); return; }
            var b = GetBalance();
            Debug.Log($"[Meshy] {b.balance} credits ({b.monthly_credits} monthly, {b.permanent_credits} permanent)");
        }
    }
}
#endif
