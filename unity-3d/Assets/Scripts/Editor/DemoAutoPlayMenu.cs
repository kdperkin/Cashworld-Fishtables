#if UNITY_EDITOR
using FishShooter.Gameplay;
using UnityEditor;
using UnityEngine;

namespace FishShooter.EditorTools
{
    /// <summary>CashWorld > Demo > Auto Play 5 Minutes: presses Play and lets the demo autopilot play hands-free.</summary>
    [InitializeOnLoad]
    public static class DemoAutoPlayMenu
    {
        const string Pending = "CashWorld.DemoPending";

        static DemoAutoPlayMenu()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
                {
                    SessionState.SetBool(Pending, false);
                    new GameObject("Demo AutoPlay").AddComponent<DemoAutoPlay>();
                }
            };
        }

        [MenuItem("CashWorld/Demo/Auto Play 5 Minutes")]
        public static void Start5()
        {
            if (EditorApplication.isPlaying) { new GameObject("Demo AutoPlay").AddComponent<DemoAutoPlay>(); return; }
            SessionState.SetBool(Pending, true);
            EditorApplication.EnterPlaymode();
        }
    }
}
#endif
