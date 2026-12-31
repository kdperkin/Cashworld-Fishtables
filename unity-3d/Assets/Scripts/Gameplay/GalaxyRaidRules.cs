using System.Collections.Generic;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Operator settings and the capture math for CashWorld: Galaxy Raid.
    /// Mirrors the manual's System Adjustment page (Chance Level, Odds Level, bets).
    ///
    /// How a catch works (standard fish-table math):
    ///   every net that touches a character rolls  P(catch) = RTP / (expected points of that character)
    ///   and when one net touches N characters, each roll is divided by N, so a shot never returns more than RTP on average.
    ///   A catch pays  points x bet  (x any multiplier).
    ///
    /// The live server (cashworld-backend) is the final word on wins once the game is connected;
    /// this local copy is what runs in the Unity editor and offline builds.
    /// </summary>
    public static class GalaxyRaidRules
    {
        // ---------- Money ----------
        // All money is stored in cents (long / int) so there are no rounding errors.
        // $1.00 of balance pays $1.00 of reward. A win = bet x pay-table multiplier.
        // Payout pacing: the most one shot can pay directly ($200). Anything above that is queued
        // and released evenly over the next PayoutReleaseSeconds, so big wins arrive as a steady rotation.
        public const long MaxPayoutPerShotCents = 20000;   // $200.00 per shot
        public const float PayoutReleaseSeconds = 20f;     // queued overflow is paid out over 20 seconds

        // No single catch can pay more than this. Hit odds are adjusted for each bet size so the return stays at the RTP.
        public const long MaxPayoutPerCatchCents = 50000;  // $500.00 per catch
        public const long MaxPayoutPerLevelBossCatchCents = 500000;  // $5,000.00 per catch for level bosses

        /// <summary>The most one catch of this character can pay (cents).</summary>
        public static long CatchCapCents(CharacterDef d) => d != null && d.IsLevelBoss ? MaxPayoutPerLevelBossCatchCents : MaxPayoutPerCatchCents;

        /// <summary>Formats cents as dollars, e.g. 1240 -> "$12.40".</summary>
        public static string Money(long cents)
        {
            string sign = cents < 0 ? "-" : "";
            long abs = System.Math.Abs(cents);
            return $"{sign}${abs / 100:N0}.{abs % 100:00}";
        }

        // ---------- Operator settings ----------
        public static OddsLevel Odds = OddsLevel.Low;  // manual default: LOW
        public static int ChanceLevel = 4;             // 1..26, higher = harder (manual default 4)
        public static int MinBet = 10;                 // cents: $0.10
        public static int MaxBet = 10000;              // cents: $100.00
        public static readonly int[] BetLadder = { 10, 20, 50, 100, 200, 300, 500, 1000, 1500, 2000, 3000, 5000, 10000 }; // $0.10 ... $100

        /// <summary>Return-to-player from the chance level: level 1 = 98.5%, each level takes 0.5% off (level 4 = 97%).</summary>
        public static float Rtp => Mathf.Clamp(0.985f - (Mathf.Clamp(ChanceLevel, 1, 26) - 1) * 0.005f, 0.80f, 0.99f);

        // ---------- Feature odds ----------
        public const float PowerUpChance = 0.25f;                       // boss caught -> Awaken Attack
        public static readonly int[] AwakenMultipliers = { 2, 2, 3, 3, 4, 5 };
        public const float LightningVariantChance = 0.07f;
        public const float VortexVariantChance = 0.05f;
        public const float RocketChance = 0.015f;                       // per paid shot
        public const float MeteorBlitzChance = 1f / 700f;               // "Fast Bombs" style free bonus
        public const float SolarStormChance = 1f / 1000f;               // "Fire Storm" style free bonus

        // Jackpot Roulette rings (x bet). Inner ring pays the most.
        public static readonly int[] RouletteOuter = { 20, 30, 40, 50, 60, 80 };
        public static readonly int[] RouletteMiddle = { 100, 120, 150, 180, 200 };
        public static readonly int[] RouletteInner = { 250, 300, 400, 500, 800 };
        public static readonly float[] RouletteRingChance = { 0.62f, 0.29f, 0.09f };

        // Thunder Dragon win multiplier (x1 to x3)
        public static readonly int[] ThunderMultipliers = { 1, 1, 1, 2, 2, 3 };

        // While a level boss is on screen it gets this share of the return and the regular characters share the rest,
        // so a shot returns the same RTP with or without a boss. Same rule as the server.
        public const float LevelBossShare = 0.15f;

        public static int RollPoints(CharacterDef d)
        {
            int lo = d.MinPoints(Odds), hi = d.MaxPoints(Odds);
            if (hi <= lo) return lo;
            // Ranges lean toward the low end, like the cabinet: big values are rarer.
            float t = Random.value;
            return Mathf.RoundToInt(Mathf.Lerp(lo, hi, t * t));
        }

        public static int RollAwaken() => AwakenMultipliers[Random.Range(0, AwakenMultipliers.Length)];

        // Base-game multiplier: any regular catch has a small chance of x2 or x3. Mirrors the server (rules.js).
        public const float BaseMultiplierChance = 0.06f;
        public static readonly int[] BaseMultipliers = { 2, 2, 3 };
        public static int RollBaseMultiplier() => BaseMultipliers[Random.Range(0, BaseMultipliers.Length)];

        /// <summary>Average points a character is worth, including its feature, used to set its catch chance.</summary>
        public static float ExpectedPoints(CharacterDef d, FishVariant v)
        {
            if (d == null) return 10f;
            float baseEv;
            switch (d.Special)
            {
                case SpecialKind.SupernovaBomb:   baseEv = 60f; break;
                case SpecialKind.LaserBeam:       baseEv = 70f; break;
                case SpecialKind.BreakingDrill:   baseEv = 70f; break;
                case SpecialKind.JackpotRoulette: baseEv = RouletteEv(); break;
                case SpecialKind.ThunderDragon:   baseEv = 300f; break;
                default:
                {
                    int lo = d.MinPoints(Odds), hi = d.MaxPoints(Odds);
                    baseEv = lo + (hi - lo) / 3f; // mean of the low-leaning roll
                    break;
                }
            }

            if (d.PowerUp)
            {
                float avgMult = 0f;
                foreach (var m in AwakenMultipliers) avgMult += m;
                avgMult /= AwakenMultipliers.Length;
                baseEv *= 1f + PowerUpChance * (avgMult - 1f);
            }

            if (!d.IsSpecial)
            {
                float avgBase = 0f;
                foreach (var m in BaseMultipliers) avgBase += m;
                avgBase /= BaseMultipliers.Length;
                baseEv *= 1f + BaseMultiplierChance * (avgBase - 1f);
            }

            if (v == FishVariant.Lightning) baseEv += 55f;   // chain of 4-10 small/medium catches
            else if (v == FishVariant.Vortex) baseEv *= 3.5f;
            return Mathf.Max(1f, baseEv);
        }

        private static readonly Dictionary<(string, int, FishVariant, int), float> _capEvCache = new Dictionary<(string, int, FishVariant, int), float>();

        private static float SpecialBaseEv(CharacterDef d)
        {
            switch (d.Special)
            {
                case SpecialKind.SupernovaBomb:   return 60f;
                case SpecialKind.LaserBeam:       return 70f;
                case SpecialKind.BreakingDrill:   return 70f;
                case SpecialKind.JackpotRoulette: return RouletteEv();
                case SpecialKind.ThunderDragon:   return 300f;
                default:                          return 10f;
            }
        }

        /// <summary>
        /// Expected payout of one catch, in multiples of the bet, with the per-catch cap applied.
        /// Because the cap is in dollars, a $100 bet hits the cap at 5x while a $1 bet hits it at 500x,
        /// so the odds are worked out for each bet size.
        /// </summary>
        public static float CappedExpectedMultiplier(CharacterDef d, FishVariant v, int bet)
        {
            if (d == null) return 10f;
            var key = (d.Id, (int)Odds, v, bet);
            if (_capEvCache.TryGetValue(key, out float cached)) return cached;

            float k = Mathf.Max(1f, CatchCapCents(d) / (float)Mathf.Max(1, bet)); // the cap, in multiples of the bet
            float ev;
            if (d.IsSpecial)
            {
                ev = Mathf.Min(SpecialBaseEv(d), k);
            }
            else
            {
                int lo = d.MinPoints(Odds), hi = d.MaxPoints(Odds);
                const int steps = 64;
                float sum = 0f;
                for (int i = 0; i < steps; i++)
                {
                    float t = (i + 0.5f) / steps;                      // quantiles of the low-leaning roll
                    float pts = hi <= lo ? lo : Mathf.Round(Mathf.Lerp(lo, hi, t * t));
                    float plain = Mathf.Min(pts, k);
                    if (d.PowerUp)
                    {
                        float awakenSum = 0f;
                        foreach (var m in AwakenMultipliers) awakenSum += Mathf.Min(pts * m, k);
                        plain = (1f - PowerUpChance) * plain + PowerUpChance * (awakenSum / AwakenMultipliers.Length);
                    }
                    sum += plain;
                }
                ev = sum / steps;
            }

            if (v == FishVariant.Lightning) ev += 55f;   // chain of 4-10 small/medium catches (each capped on its own)
            else if (v == FishVariant.Vortex) ev *= 3.5f;
            ev = Mathf.Max(0.01f, ev);
            _capEvCache[key] = ev;
            return ev;
        }

        /// <summary>Catch roll for one character. sharedHits = how many characters the same net touched. bet is in cents.</summary>
        public static bool RollCapture(CharacterDef d, FishVariant v, int sharedHits, int bet)
        {
            // Every character stays beatable whatever the pace says, as on the server: the pace lowers what big ones pay (PayShare).
            float ease = Mathf.Max(1f, PayoutLimits.OddsMultiplier);
            float p = Mathf.Max(BigMinChance, Rtp / CappedExpectedMultiplier(d, v, bet)) / Mathf.Max(1, sharedHits) * ease;
            return Random.value < p;
        }

        /// <summary>Bosses fall at least 1 shot in 50. What a rarer one gains in chance it gives up in prize. Same as the server (rules.js aimedCatch).</summary>
        public const float BigMinChance = 0.02f;
        /// <summary>The least a big character pays, as a share of its full prize (limits.js BIG_PAY_FLOOR).</summary>
        public const float BigPayFloor = 0.25f;

        /// <summary>Set by the server: the share of their full prize big characters pay right now (the pace).</summary>
        public static float ServerPayScale = 1f;

        /// <summary>Same test as the server's isSmall: these always pay their full prize.</summary>
        public static bool IsSmall(CharacterDef d) => d != null && !d.IsSpecial && !d.PowerUp && !d.IsLevelBoss && d.LowMax <= 10;

        /// <summary>The share of its listed prize this character pays right now.</summary>
        public static float PayShare(CharacterDef d, FishVariant v, int bet)
        {
            if (d == null) return 1f;
            bool online = CashWorldServer.Online;
            float rtp = online ? 0.97f : Rtp;
            float share = Mathf.Min(1f, rtp / CappedExpectedMultiplier(d, v, bet) / BigMinChance);
            if (IsSmall(d)) return share;
            return share * (online ? ServerPayScale : Mathf.Clamp(PayoutLimits.OddsMultiplier, BigPayFloor, 1f));
        }

        // ---------- Per-shot outcome ----------
        // Each paid shot is decided once, when it is fired. Every character gets an equal share of the return,
        // so the expected payout per shot is the RTP wherever the fish are. Aim decides how it looks, not whether it pays.
        private static readonly Dictionary<(int, int, int, string), (float[] cum, CharacterDef[] defs)> _prizeCache
            = new Dictionary<(int, int, int, string), (float[], CharacterDef[])>();

        /// <summary>Decides what a paid shot wins. Returns the character to pay out, or null if the shot pays nothing.</summary>
        public static CharacterDef RollShotPrize(int bet, CharacterDef levelBoss = null)
        {
            if (levelBoss != null && !levelBoss.IsLevelBoss) levelBoss = null;
            var key = (bet, ChanceLevel, (int)Odds, levelBoss != null ? levelBoss.Id : "");
            if (!_prizeCache.TryGetValue(key, out var table))
            {
                var list = new List<CharacterDef>();
                foreach (var d in GalaxyRaidPaytable.All) if (!d.IsLevelBoss) list.Add(d);
                var defs = new CharacterDef[list.Count + (levelBoss != null ? 1 : 0)];
                var cum = new float[defs.Length];
                float running = 0f;
                float baseShare = levelBoss != null ? 1f - LevelBossShare : 1f;
                // Each character's share of the return, set per character (ReturnShare). Equal shares by default.
                float totalShare = 0f;
                foreach (var d in list) totalShare += Mathf.Max(0f, d.ReturnShare);
                for (int i = 0; i < list.Count; i++)
                {
                    var d = list[i];
                    defs[i] = d;
                    float share = Rtp * baseShare * Mathf.Max(0f, d.ReturnShare) / Mathf.Max(0.0001f, totalShare);
                    running += share / CappedExpectedMultiplier(d, FishVariant.Normal, bet);
                    cum[i] = running;
                }
                if (levelBoss != null)
                {
                    running += Rtp * LevelBossShare / CappedExpectedMultiplier(levelBoss, FishVariant.Normal, bet);
                    defs[defs.Length - 1] = levelBoss;
                    cum[defs.Length - 1] = running;
                }
                if (running > 1f) Debug.LogWarning($"[GalaxyRaid] Prize chances add up to {running:0.00} at bet {Money(bet)}; they must stay under 1.");
                table = (cum, defs);
                _prizeCache[key] = table;
            }

            // Payout limits scale every chance down together, so draw against the scaled chances
            float mult = PayoutLimits.OddsMultiplier;
            if (mult <= 0f) return null;
            float u = Random.value / mult;
            for (int i = 0; i < table.cum.Length; i++)
                if (u < table.cum[i]) return table.defs[i];
            return null;
        }

        public static float RouletteEv()
        {
            return RouletteRingChance[0] * Avg(RouletteOuter) + RouletteRingChance[1] * Avg(RouletteMiddle) + RouletteRingChance[2] * Avg(RouletteInner);
        }

        private static float Avg(int[] a)
        {
            float s = 0f;
            foreach (var x in a) s += x;
            return s / a.Length;
        }
    }
}
