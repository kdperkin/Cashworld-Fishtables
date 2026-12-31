using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// "Poseidon's Treasure" bonus show, played when a boss is caught (reference video 2):
    /// the sea-foam frame closes in, a counter under the boss rolls up with a "+amount" pop on every step,
    /// gold bursts and coins fly, two lightning dragons sweep across, then a ribbon banner slams in with
    /// the multiplier and total, and the screen flashes gold.
    /// Every number shown adds up to the win the game already paid (from the server when signed in).
    /// It never changes the payout. Cosmetic only.
    /// </summary>
    public class TreasureBonus : MonoBehaviour
    {
        public static bool Running { get; private set; }

        public static void Begin(Vector3 worldPos, long winCents, long betCents)
        {
            if (winCents <= 0 || Running) return;
            var go = new GameObject("TreasureBonus");
            go.AddComponent<TreasureBonus>().StartCoroutine(go.GetComponent<TreasureBonus>().Run(worldPos, winCents, betCents));
        }

        /// <summary>Whole dollars as before; cents only when there are any (25 and 50 cent bets).</summary>
        private static string Dollars(long cents) => cents % 100 == 0 ? (cents / 100).ToString("N0") : (cents / 100.0).ToString("N2");

        private IEnumerator Run(Vector3 pos, long winCents, long betCents)
        {
            Running = true;
            long total = winCents;                          // cents
            long mult = betCents > 0 ? winCents / System.Math.Max(1L, betCents) : 0;

            ArcadeFx.Frame(true);
            FishShooter.Audio.SoundManager.Instance?.Say(Random.value < 0.5f ? "Winner_2" : "Winner_3", true);
            FishShooter.Audio.SoundManager.Instance?.PlayImported("Treasure/Treasure_Reveal");

            // counter badge on screen, under where the boss was
            var counter = MakeCounter(pos, out RectTransform counterRt);

            // roll the counter up in steps; each step is one "+amount" pop with a gold burst
            int steps = (int)Mathf.Clamp(total / 500, 4, 10);
            long shown = 0;
            for (int i = 1; i <= steps; i++)
            {
                long next = i == steps ? total : total * i / steps;
                long add = next - shown;
                shown = next;
                if (add > 0) Pop(counterRt, "+" + Dollars(add));
                counter.text = Dollars(shown) + (mult > 0 ? "  x" + mult : "");

                Vector3 jitter = new Vector3(Random.Range(-2f, 2f), Random.Range(-1.2f, 1.6f), 0f);
                CasinoFx.Burst(pos + jitter, Random.Range(2.5f, 4f), new Color(1f, 0.8f, 0.25f), 0.6f);
                GalaxyFx.CoinBurst(pos + jitter, 10);
                FishShooter.Audio.SoundManager.Instance?.PlayCoin();
                if (i == steps / 2) StartCoroutine(DragonSweep());
                yield return new WaitForSeconds(0.38f);
            }

            yield return new WaitForSeconds(0.4f);
            counterRt.parent.gameObject.SetActive(false);   // the banner carries the numbers now, so the counter steps aside
            ArcadeFx.GoldScreenFlash(1f);
            ArcadeFx.BannerSlam("POSEIDON'S TREASURE", mult > 0 ? "x" + mult : "", Dollars(total), 3f);
            FishShooter.Audio.SoundManager.Instance?.PlayJackpot();
            GalaxyFx.Shake(0.6f, 0.4f);

            yield return new WaitForSeconds(2.6f);
            Destroy(counterRt.parent.gameObject);
            ArcadeFx.Frame(false);
            Running = false;
            Destroy(gameObject);
        }

        // two lightning "dragons" sweep across the screen in opposite directions
        private IEnumerator DragonSweep()
        {
            var colors = new[] { new Color(0.4f, 0.85f, 1f), new Color(1f, 0.85f, 0.3f) };
            for (int d = 0; d < 2; d++)
            {
                float y = d == 0 ? 0.68f : 0.35f;
                float dir = d == 0 ? 1f : -1f;
                StartCoroutine(Serpent(y, dir, colors[d]));
                yield return new WaitForSeconds(0.25f);
            }
        }

        private IEnumerator Serpent(float viewY, float dir, Color c)
        {
            const float dur = 1.6f;
            Vector3 prev = GalaxyFx.ViewportToLane(dir > 0 ? -0.1f : 1.1f, viewY);
            for (float t = 0; t < dur; t += 0.05f)
            {
                float k = t / dur;
                float x = dir > 0 ? Mathf.Lerp(-0.1f, 1.1f, k) : Mathf.Lerp(1.1f, -0.1f, k);
                Vector3 p = GalaxyFx.ViewportToLane(x, viewY + Mathf.Sin(k * 12f) * 0.06f);
                GalaxyFx.Bolt(prev, p, c, 0.9f, 0.45f, 4, 0.4f);
                GalaxyFx.Bolt(prev, p, Color.white, 0.3f, 0.35f, 4, 0.2f);
                prev = p;
                yield return new WaitForSeconds(0.05f);
            }
        }

        private static TextMeshProUGUI MakeCounter(Vector3 world, out RectTransform rt)
        {
            var canvasGo = new GameObject("TreasureCounter", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 905;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var badge = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            rt = (RectTransform)badge.transform;
            rt.SetParent(canvasGo.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.38f);
            rt.sizeDelta = new Vector2(560f, 110f);
            badge.GetComponent<Image>().color = new Color(0.12f, 0.05f, 0.2f, 0.85f);
            badge.GetComponent<Image>().raycastTarget = false;

            var tGo = new GameObject("Value", typeof(RectTransform));
            var trt = (RectTransform)tGo.transform;
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            var tmp = tGo.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 72f;
            tmp.raycastTarget = false;
            CasinoText.Apply(tmp, "0", CasinoText.Style.Win, new Color(1f, 0.9f, 0.4f));
            return tmp;
        }

        // "+amount" rises from the counter and fades
        private void Pop(RectTransform counter, string text)
        {
            var go = new GameObject("Plus", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(counter.parent, false);
            rt.anchorMin = rt.anchorMax = counter.anchorMin;
            rt.sizeDelta = new Vector2(500f, 100f);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 64f;
            tmp.raycastTarget = false;
            CasinoText.Apply(tmp, text, CasinoText.Style.Win, new Color(1f, 0.95f, 0.5f));
            StartCoroutine(Rise(rt, tmp));
        }

        private static IEnumerator Rise(RectTransform rt, TextMeshProUGUI tmp)
        {
            float x = Random.Range(-120f, 120f);
            for (float t = 0; t < 0.9f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.9f;
                rt.anchoredPosition = new Vector2(x, 70f + k * 160f);
                rt.localScale = Vector3.one * (1f + 0.3f * Mathf.Sin(Mathf.Clamp01(t / 0.2f) * Mathf.PI * 0.5f));
                var c = tmp.color; c.a = 1f - k * k; tmp.color = c;
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
        }
    }
}
