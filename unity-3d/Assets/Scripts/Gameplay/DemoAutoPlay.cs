using System.Collections;
using FishShooter.Environment;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Demo autopilot for watching gameplay hands-free (editor or a show screen). Plays offline on the test balance,
    /// so no real points are spent, shoots characters on its own for a set time, and shows a background jump early on.
    /// Start it from the menu CashWorld > Demo > Auto Play 5 Minutes (or add this component in Play mode).
    /// </summary>
    public class DemoAutoPlay : MonoBehaviour
    {
        public float minutes = 5f;
        public float shotsPerSecond = 3f;
        [Tooltip("Show one portal jump this many seconds in, so it can be seen without waiting.")] public float firstJumpAt = 25f;

        private float _end;

        private IEnumerator Start()
        {
            _end = Time.time + minutes * 60f;
            // pick offline test play on the sign-in screen
            yield return null;
            var login = FindAnyObjectByType<CashWorldLogin>();
            if (login != null && !CashWorldServer.Online) login.PlayOffline();
            Debug.Log($"[Demo] Auto play for {minutes} minutes (offline test balance).");
            StartCoroutine(EarlyJump());

            var cannon = FindAnyObjectByType<PlayerCannon>();
            while (Time.time < _end)
            {
                yield return new WaitForSeconds(1f / Mathf.Max(0.2f, shotsPerSecond));
                if (cannon == null) { cannon = FindAnyObjectByType<PlayerCannon>(); continue; }
                if (CashWorldServer.Online) continue;              // never spend real points
                var gm = GameManager.Instance;
                if (gm != null && gm.BalanceCents < 2000) gm.AddCoins(100000);   // keep the test balance topped up
                var target = PickTarget();
                if (target != null) cannon.AutoShootAt(target.transform.position, target);
            }
            Debug.Log("[Demo] Auto play finished.");
            Destroy(this);
        }

        private IEnumerator EarlyJump()
        {
            yield return new WaitForSeconds(firstJumpAt);
            var d = CosmicBackdropDirector.Instance;
            if (d != null) d.Next();
        }

        private static FishCreature PickTarget()
        {
            var boss = FishSpawner.FindAliveLevelBoss();
            if (boss != null && Random.value < 0.6f && OnScreen(boss)) return boss;   // focus the boss when one is up
            FishCreature pick = null; int seen = 0;
            foreach (var f in FishCreature.Active)
            {
                if (f == null || f.IsDead || !OnScreen(f)) continue;
                seen++;
                if (Random.Range(0, seen) == 0) pick = f;
            }
            return pick;
        }

        private static bool OnScreen(FishCreature f)
        {
            var cam = Camera.main;
            if (cam == null) return true;
            var v = cam.WorldToViewportPoint(f.transform.position);
            return v.z > 0 && v.x > 0.05f && v.x < 0.95f && v.y > 0.15f && v.y < 0.95f;
        }
    }
}
