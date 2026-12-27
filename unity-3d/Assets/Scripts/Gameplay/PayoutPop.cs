using TMPro;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Floating payout on each capture: the win amount pops up above the character,
    /// with a multiplier label (x50, x20, ...) when the win is a big multiple of the bet.
    /// Cosmetic only. The amount comes from the game's own win value, never from this script.
    /// </summary>
    public static class PayoutPop
    {
        /// <summary>Show the win above a character. winCents and betCents are in cents, as the game uses them.</summary>
        public static void Show(Vector3 worldPos, long winCents, long betCents, bool boss)
        {
            if (winCents <= 0) return;
            long points = winCents / 100;
            var amountColor = boss ? new Color(1f, 0.55f, 0.15f) : new Color(1f, 0.85f, 0.3f);
            Spawn(worldPos + Vector3.up * 0.6f, points.ToString("N0"), amountColor, boss ? 9f : 7f);

            if (betCents > 0)
            {
                long mult = winCents / System.Math.Max(1L, betCents);
                if (mult >= 5)
                    Spawn(worldPos - Vector3.up * 0.2f, "x" + mult, new Color(1f, 0.4f, 0.9f), boss ? 8f : 6f);
            }
        }

        private static void Spawn(Vector3 pos, string text, Color color, float size)
        {
            var go = new GameObject("PayoutPop", typeof(TextMeshPro), typeof(PayoutPopFx));
            go.transform.position = pos;
            var tmp = go.GetComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.outlineWidth = 0.25f;
            tmp.outlineColor = new Color32(40, 10, 60, 255);
            tmp.raycastTarget = false;
            go.GetComponent<PayoutPopFx>().Init();
        }

        private static long 
    }

    /// <summary>Moves a payout up, grows it briefly, fades it and removes it.</summary>
    public class PayoutPopFx : MonoBehaviour
    {
        private const float Life = 1.1f;
        private float _t;
        private TextMeshPro _tmp;
        private Vector3 _start;

        public void Init()
        {
            _tmp = GetComponent<TextMeshPro>();
            _start = transform.position;
        }

        private void Update()
        {
            _t += Time.deltaTime;
            float k = Mathf.Clamp01(_t / Life);
            transform.position = _start + Vector3.up * (k * 1.2f);
            float pop = 1f + 0.35f * Mathf.Sin(Mathf.Clamp01(_t / 0.25f) * Mathf.PI * 0.5f);
            transform.localScale = Vector3.one * 0.06f * pop;
            if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;
            if (_tmp != null)
            {
                var c = _tmp.color;
                c.a = 1f - Mathf.Pow(k, 3f);
                _tmp.color = c;
            }
            if (_t >= Life) Destroy(gameObject);
        }
    }
}
