using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// ============================================================
//  CashWorld — NetFish.cs
//  Add to every 3D fish prefab (it needs a Collider). Set fishId
//  to the roster id the server knows:
//    small_fish, clownfish, pufferfish, squid, turtle,
//    shark, octopus, whale, crab_king, dragon
//  The server ignores anything else, so a hacked client can't
//  claim a fish is worth more than it is.
//
//  Movement, models and animation are yours — this script only
//  handles "a bullet hit me" and "the server says I'm caught".
// ============================================================

namespace CashWorld.Net
{
    [RequireComponent(typeof(Collider))]
    public class NetFish : MonoBehaviour
    {
        [Tooltip("Roster id, e.g. shark")]
        public string fishId = "small_fish";

        [Header("Hooks for your effects")]
        public UnityEvent<long> onCaptured = new UnityEvent<long>();   // payout
        public UnityEvent onHitNotCaptured = new UnityEvent();

        [Tooltip("Destroy the fish after this many seconds once captured (0 = never; handle it in onCaptured)")]
        public float destroyAfterCapture = 0.8f;

        public bool IsCaptured { get; private set; }

        /// <summary>Called by NetBullet when it touches this fish.</summary>
        public void OnBulletHit(NetBullet bullet)
        {
            var session = FishTableSession.Current;
            if (session == null) return;
            session.ReportHit(fishId, bullet.weapon, bullet.multiplier, result =>
            {
                if (this == null) return;                 // fish already swam off / destroyed
                if (result.captured && !IsCaptured)
                {
                    IsCaptured = true;
                    GetComponent<Collider>().enabled = false;
                    onCaptured.Invoke(result.payout);
                    if (destroyAfterCapture > 0) StartCoroutine(CaptureAndRemove());
                }
                else if (!result.captured)
                {
                    onHitNotCaptured.Invoke();
                }
                // If two bullets capture the same fish, both bets were real and both paid —
                // the balance already includes both; only one capture animation plays.
            });
        }

        IEnumerator CaptureAndRemove()
        {
            Vector3 start = transform.localScale;
            float t = 0;
            while (t < destroyAfterCapture)
            {
                t += Time.deltaTime;
                transform.Rotate(0, 540f * Time.deltaTime, 0, Space.World);
                transform.localScale = Vector3.Lerp(start, Vector3.zero, t / destroyAfterCapture);
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
