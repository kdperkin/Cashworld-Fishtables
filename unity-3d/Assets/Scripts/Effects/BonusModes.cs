using System.Collections;
using UnityEngine;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// Free timed bonus games that can start at random while playing:
    ///   METEOR BLITZ  - free rapid fire for a limited time                       (manual: Fast Bombs)
    ///   SOLAR STORM   - free fire; catches add time and raise a multiplier that  (manual: Fire Storm)
    ///                   is applied to everything won during the storm at the end
    /// During a bonus, shots cost nothing.
    /// </summary>
    public class BonusModes : MonoBehaviour
    {
        public enum Mode { None, MeteorBlitz, SolarStorm }

        private static BonusModes _instance;
        public static Mode Current { get; private set; }
        public static bool FreePlay => Current != Mode.None;
        public static float FireRateBoost => Current == Mode.None ? 1f : 2f;

        private long _won;
        private int _catches;
        private int _mult = 1;
        private float _left;

        private static BonusModes Instance
        {
            get
            {
                if (_instance == null) _instance = new GameObject("BonusModes").AddComponent<BonusModes>();
                return _instance;
            }
        }

        /// <summary>Called after every paid shot.</summary>
        public static void TryTrigger()
        {
            if (FreePlay || GameManager.InputBlocked) return;
            float r = Random.value;
            if (r < GalaxyRaidRules.SolarStormChance) Instance.StartCoroutine(Instance.Run(Mode.SolarStorm));
            else if (r < GalaxyRaidRules.SolarStormChance + GalaxyRaidRules.MeteorBlitzChance) Instance.StartCoroutine(Instance.Run(Mode.MeteorBlitz));
        }

        /// <summary>GameManager reports every win here so the storm can count it.</summary>
        public static void OnWin(long amount)
        {
            if (_instance == null || Current == Mode.None) return;
            _instance._won += amount;
            _instance._catches++;
            if (Current == Mode.SolarStorm)
            {
                _instance._left = Mathf.Min(_instance._left + 0.5f, 20f);
                int newMult = Mathf.Min(5, 1 + _instance._catches / 6);
                if (newMult > _instance._mult)
                {
                    _instance._mult = newMult;
                    RaidBanner.Show("x" + newMult, new Color(1f, 0.5f, 0.15f), 1.0f);
                    WinBanner.Show("Multiplier", 1.4f);
                    FishShooter.Audio.SoundManager.Instance?.PlayImported("Synth/Multiplier_Ding", 1f + 0.08f * newMult);
                }
            }
        }

        private IEnumerator Run(Mode mode)
        {
            Current = mode;
            _won = 0; _catches = 0; _mult = 1;
            _left = mode == Mode.SolarStorm ? 12f : 10f;
            string title = mode == Mode.SolarStorm ? "SOLAR STORM" : "METEOR BLITZ";
            Color color = mode == Mode.SolarStorm ? new Color(1f, 0.45f, 0.15f) : new Color(0.55f, 0.8f, 1f);
            RaidBanner.Show(title, color, 2.2f);
            WinBanner.Show(mode == Mode.SolarStorm ? "Free_Spins" : "Bonus_Round", 2.2f);
            FishShooter.Audio.SoundManager.Instance?.PlayImported("Synth/Bonus_Fanfare", 1f);
            GalaxyFx.Shake(0.3f, 0.5f);

            while (_left > 0f)
            {
                _left -= Time.deltaTime;
                string mult = mode == Mode.SolarStorm ? $"   x{_mult}" : "";
                RaidBanner.SetTimer($"{title}  {Mathf.CeilToInt(_left)}s  FREE SHOTS{mult}   {GalaxyRaidRules.Money(_won)}", color);
                yield return null;
            }

            Current = Mode.None;
            RaidBanner.ClearTimer();
            long final = _won;
            if (mode == Mode.SolarStorm && _mult > 1 && _won > 0)
            {
                long bonus = _won * (_mult - 1);      // each catch was already paid once
                final = _won * _mult;
                GameManager.Instance?.AddWinnings(bonus, null);
            }
            RaidBanner.ShowWin(title, final, new Color(1f, 0.82f, 0.2f), 3f);
            if (final > 0)
            {
                WinBanner.Show("Bonus_Round", 2.4f);
                FishShooter.Audio.SoundManager.Instance?.PlayImported("Treasure/Gold_Burst", 1f);
            }
        }
    }
}
