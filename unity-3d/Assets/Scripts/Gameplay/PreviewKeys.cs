#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Unity editor only. Keys that show the big moments on demand while in Play mode, signed in or not:
    ///   J = jackpot page,  K = beat the small characters on screen,  B = beat the biggest character on screen.
    /// Pictures and sound only: nothing is paid, and nothing reaches the server or the balance. Not in a built game.
    /// </summary>
    public class PreviewKeys : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindAnyObjectByType<PlayerCannon>() == null) return;
            DontDestroyOnLoad(new GameObject("PreviewKeys", typeof(PreviewKeys)));
            Debug.Log("[Preview] Click the Game view, then: J = jackpot page, K = beat small characters, B = beat the biggest one. Nothing is paid.");
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.jKey.wasPressedThisFrame) JackpotPopup.Show("GRAND JACKPOT", 125000);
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
