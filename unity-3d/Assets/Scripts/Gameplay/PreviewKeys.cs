#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Unity editor only. Keys that show the big moments on demand while in Play mode, signed in or not:
    ///   J = jackpot scenes (again for the next one),  K = beat the small characters on screen,  B = beat the biggest character on screen.
    /// Pictures and sound only: nothing is paid, and nothing reaches the server or the balance. Not in a built game.
    /// </summary>
    public class PreviewKeys : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindAnyObjectByType<PlayerCannon>() == null) return;
            Application.runInBackground = true;   // keep playing while another window is in front
            DontDestroyOnLoad(new GameObject("PreviewKeys", typeof(PreviewKeys)));
            Debug.Log("[Preview] Click the Game view, then: J = jackpot scenes (press again for the next one), K = beat small characters, B = beat the biggest one. Nothing is paid.");
        }

        private int _jack;

        /// <summary>Films all three jackpot scenes to _mcp/film (one motion-JPEG and one sound list each).</summary>
        public static void Film()
        {
            var p = FindAnyObjectByType<PreviewKeys>();
            if (p != null) p.StartCoroutine(p.FilmRun());
        }

        private System.Collections.IEnumerator FilmRun()
        {
            const int fps = 24, w = 1280, h = 720;
            string dir = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "_mcp", "film");
            System.IO.Directory.CreateDirectory(dir);
            var cam = new GameObject("FilmCamera").AddComponent<Camera>();
            cam.transform.position = new Vector3(0, -3000, 0); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.enabled = false;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            string[] tiers = { "GRAND JACKPOT", "MEGA JACKPOT", "MAJOR JACKPOT" };
            long[] cents = { 7500, 12500, 3750 };
            Time.captureFramerate = fps;
            for (int s = 0; s < 3; s++)
            {
                JackpotPopup.Cues.Clear();
                JackpotPopup.FilmStep = 1f / fps;
                JackpotPopup.ShowScene(s, tiers[s], cents[s]);
                using (var f = System.IO.File.Create(System.IO.Path.Combine(dir, "scene" + s + ".mjpeg")))
                    for (int i = 0; i < fps * 14 && JackpotPopup.IsOpen; i++)
                    {
                        yield return null;
                        if (!JackpotPopup.IsOpen) break;
                        JackpotPopup.FilmFrame(cam, rt);
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                        RenderTexture.active = null;
                        var j = tex.EncodeToJPG(88);
                        f.Write(j, 0, j.Length);
                    }
                System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "scene" + s + ".cues"), JackpotPopup.Cues);
            }
            JackpotPopup.FilmStep = 0f; Time.captureFramerate = 0;
            Destroy(cam.gameObject); Destroy(rt); Destroy(tex);
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "done.txt"), System.DateTime.Now.ToString("HH:mm:ss"));
            Debug.Log("[Preview] jackpot film done");
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.jKey.wasPressedThisFrame)
            {
                string[] tiers = { "GRAND JACKPOT", "MEGA JACKPOT", "MAJOR JACKPOT" };
                long[] cents = { 7500, 12500, 3750 };
                JackpotPopup.ShowScene(_jack % 3, tiers[_jack % 3], cents[_jack % 3]);   // J again = the next scene
                _jack++;
            }
            if (kb.kKey.wasPressedThisFrame)
                foreach (var f in new List<FishCreature>(FishCreature.Active))
                    if (f != null && f.Def != null && f.Def.Tier == CharacterTier.Small && GalaxyFx.OnScreen(f.transform.position)) f.PreviewDefeat(f.Def.LowMax);
            if (kb.bKey.wasPressedThisFrame)
            {
                FishCreature big = null;
                foreach (var f in FishCreature.Active)
                    if (f != null && f.Def != null && GalaxyFx.OnScreen(f.transform.position) && (big == null || f.Def.LowMax > big.Def.LowMax)) big = f;
                if (big != null) big.PreviewDefeat(Mathf.Max(20f, big.Def.LowMax));
            }
        }
    }
}
#endif
