using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Hit and catch effects modelled on the reference video:
    /// - every hit: a gold starburst with sparks and glitter (reference video 2), and the character
    ///   flashes gold for a moment (done in FishCreature);
    /// - every catch: a large golden glow that blooms out from the character, a white core flash,
    ///   and a shower of gold coins; big wins shake the view.
    /// Cosmetic only.
    /// </summary>
    public static class ImpactFx
    {
        static readonly Color HitCore = new Color(1f, 0.92f, 1f);
        static readonly Color HitPink = new Color(1f, 0.45f, 0.85f);
        static readonly Color Gold = new Color(1f, 0.78f, 0.2f);

        static readonly Color BeamPurple = new Color(0.75f, 0.35f, 1f);

        /// <summary>Jagged purple-and-white lightning beam from the cannon to the target (reference-video style).</summary>
        public static void Lightning(Vector3 from, Vector3 to)
        {
            float len = Vector3.Distance(from, to);
            int seg = Mathf.Clamp(Mathf.RoundToInt(len / 1.2f), 6, 18);
            float jitter = Mathf.Clamp(len * 0.025f, 0.15f, 0.6f);
            GalaxyFx.Bolt(from, to, BeamPurple, 0.45f, 0.14f, seg, jitter);       // outer purple glow
            GalaxyFx.Bolt(from, to, HitPink, 0.22f, 0.12f, seg, jitter * 0.7f);   // pink layer
            GalaxyFx.Bolt(from, to, Color.white, 0.09f, 0.10f, seg, jitter * 0.4f); // white-hot core
            GalaxyFx.FlashBall(from, 0.5f, HitCore, 0.1f, 5f);                     // muzzle flash
        }

        /// <summary>
        /// Gold starburst where a shot lands (reference video 2): a white-hot core, a gold flare,
        /// gold sparks shooting out and a few glittering sparkles. Bosses get a bigger burst.
        /// </summary>
        public static void Hit(Vector3 pos, float size, bool boss)
        {
            float r = Mathf.Clamp(size * 0.35f, 0.6f, boss ? 3f : 1.6f);
            GalaxyFx.FlashBall(pos, r * 0.8f, Color.white, 0.14f, 7f);
            GalaxyFx.FlashBall(pos, r * 1.7f, Gold, 0.24f, 4f);
            int sparks = boss ? 8 : 6;
            float a0 = Random.Range(0f, 360f);
            for (int i = 0; i < sparks; i++)
            {
                float a = (a0 + i * 360f / sparks + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                float len = r * Random.Range(1.4f, 2.6f);
                GalaxyFx.Bolt(pos, pos + dir * len, new Color(1f, 0.85f, 0.35f), 0.1f, 0.2f, 3, r * 0.12f);
            }
            for (int i = 0; i < (boss ? 5 : 3); i++)   // glitter
                GalaxyFx.FlashBall(pos + (Vector3)(Random.insideUnitCircle * r * 2f), r * 0.25f, new Color(1f, 0.95f, 0.7f), 0.3f, 6f);
        }

        /// <summary>Golden bloom and coin shower when a character is caught. winMultiple = win / bet.</summary>
        public static void Catch(Vector3 pos, float size, float winMultiple, bool boss)
        {
            float k = Mathf.Clamp01(Mathf.Log10(Mathf.Max(1f, winMultiple)) / 2.5f);   // 1x -> 0, ~300x -> 1
            float r = Mathf.Lerp(Mathf.Max(1.5f, size * 0.6f), Mathf.Max(6f, size * 1.4f), boss ? 1f : k);
            GalaxyFx.FlashBall(pos, r * 0.45f, Color.white, 0.25f, 7f);
            GalaxyFx.FlashBall(pos, r, Gold, boss ? 0.9f : 0.55f, 4.5f);
            if (k > 0.35f || boss) GalaxyFx.FlashBall(pos, r * 1.5f, new Color(1f, 0.9f, 0.5f), 0.8f, 2.5f);
            GalaxyFx.CoinBurst(pos, Mathf.RoundToInt(Mathf.Lerp(6f, 40f, boss ? 1f : k)));
            if (boss || k > 0.6f) GalaxyFx.Shake(boss ? 0.6f : 0.35f, 0.25f);
        }
    }
}
