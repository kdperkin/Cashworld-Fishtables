#if UNITY_EDITOR
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// EDITOR ONLY visual test. Draws the lightning beam from the cannon to a random on-screen character
    /// and plays a local net hit on it, a few times a second, so hit / catch / payout effects can be checked
    /// without anyone tapping. It never calls the server and never pays (GameManager ignores local wins while
    /// signed in), so no balance changes. Not compiled into builds.
    /// </summary>
    public class EditorTestFire : MonoBehaviour
    {
        private static EditorTestFire _instance;
        private float _next;

        public static void SetOn(bool on)
        {
            if (on && _instance == null)
            {
                Application.runInBackground = true;   // keep the game running while the Unity window isn't in front (editor test only)
                _instance = new GameObject("EditorTestFire").AddComponent<EditorTestFire>();
                Debug.Log("[EditorTestFire] on (visual only, no server shots).");
            }
            else if (!on && _instance != null)
            {
                Destroy(_instance.gameObject);
                _instance = null;
                Debug.Log("[EditorTestFire] off.");
            }
        }

        private void Update()
        {
            if (Time.time < _next) return;
            _next = Time.time + 0.3f;
            var cannon = FindAnyObjectByType<PlayerCannon>();
            var list = GalaxyFx.AliveOnScreen();
            if (cannon == null) return;
            if (list == null || list.Count < 4) { FishSpawner.Instance?.SpawnRandomFish(); return; }   // test targets
            var fish = list[Random.Range(0, list.Count)];
            if (fish == null || fish.IsDead) return;
            ImpactFx.Lightning(cannon.MuzzlePosition, fish.transform.position);
            int bet = GameManager.Instance != null ? Mathf.Max(1, GameManager.Instance.EffectiveBet) : 100;
            fish.OnNetHit(bet, 1);
        }
    }
}
#endif
