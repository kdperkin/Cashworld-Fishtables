using UnityEngine;

namespace FishShooter.Gameplay
{
    public enum GalaxySkill { Freeze, Laser, Bomb }

    /// <summary>
    /// Cooldown timers and armed state for the three skills. Client only: it does not charge points or decide hits.
    /// Laser and Bomb change what the next shot hits, so they are only sent to the server once the server supports them
    /// (see docs/GALAXY_RAID_GROUNDS_AND_SKILLS.md). Freeze is visual and timing only.
    /// </summary>
    public sealed class GalaxyRaidSkills
    {
        public const float FreezeDuration = 4f;
        public const float FreezeSpeed = 0.2f;

        // Cooldown in seconds, and the cost as a multiple of the bet (0 = free).
        public static float Cooldown(GalaxySkill s) => s switch
        {
            GalaxySkill.Freeze => 20f,
            GalaxySkill.Laser => 25f,
            GalaxySkill.Bomb => 30f,
            _ => 0f,
        };

        public static int CostMultiple(GalaxySkill s) => s switch
        {
            GalaxySkill.Laser => 2,
            GalaxySkill.Bomb => 3,
            _ => 0,
        };

        /// <summary>Bomb blast radius in world-space units on the play field (150 px in the handoff's design).</summary>
        public const float BombRadius = 150f;

        private readonly float[] _readyAt = new float[3];
        private float _freezeUntil = -1f;
        private GalaxySkill? _armed;

        public bool IsReady(GalaxySkill s, float now) => now >= _readyAt[(int)s];

        /// <summary>Seconds left on the cooldown, or 0 when ready.</summary>
        public float Remaining(GalaxySkill s, float now) => Mathf.Max(0f, _readyAt[(int)s] - now);

        public bool Freezing(float now) => now < _freezeUntil;

        /// <summary>Fish speed multiplier right now: 0.2 while frozen, 1 otherwise.</summary>
        public float FishSpeedScale(float now) => Freezing(now) ? FreezeSpeed : 1f;

        public GalaxySkill? Armed => _armed;

        /// <summary>Use a skill if it's ready. Returns false if it's cooling down or another armed skill is waiting.</summary>
        public bool TryUse(GalaxySkill s, float now)
        {
            if (!IsReady(s, now)) return false;
            if (s != GalaxySkill.Freeze && !GalaxyRaidFeatures.ServerSkillsReady) return false;
            if (s != GalaxySkill.Freeze && _armed.HasValue) return false;

            _readyAt[(int)s] = now + Cooldown(s);
            if (s == GalaxySkill.Freeze) _freezeUntil = now + FreezeDuration;
            else _armed = s;
            return true;
        }

        /// <summary>Call when the armed shot has fired.</summary>
        public void ConsumeArmed() => _armed = null;
    }
}
