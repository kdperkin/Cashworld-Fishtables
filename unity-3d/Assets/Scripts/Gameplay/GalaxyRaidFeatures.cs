namespace FishShooter.Gameplay
{
    /// <summary>
    /// Switches for the fishing-grounds work (see docs/GALAXY_RAID_GROUNDS_AND_SKILLS.md).
    /// Off by default: with FishingGrounds off, Galaxy Raid plays exactly as before.
    /// Turn it on only when the server supports the ground ladders and skill costs.
    /// </summary>
    public static class GalaxyRaidFeatures
    {
        public static bool FishingGrounds = true;

        /// <summary>
        /// Laser and Bomb change what a shot hits and charge a bet multiple, so they stay off until the
        /// server supports them and the owner approves. Freeze does not change hits and is not gated by this.
        /// </summary>
        public static bool ServerSkillsReady = true;

        /// <summary>Online 4-player tables (MultiplayerTable + server galaxyTables). Off: this build is single player.
        /// The arcade cabinet (4 seats on one touchscreen) will be its own multiplayer build.</summary>
        public static bool Multiplayer = false;

        /// <summary>
        /// Sample scene test setting. In the Unity editor, when NOT signed in to the server, the local payout
        /// limits and pacing are skipped and catch chances are raised, so characters fall quickly while testing.
        /// It never applies to signed-in (server) play or to a built game: the server decides those.
        /// </summary>
        public static bool SampleHighPace = true;

        /// <summary>Catch-chance multiplier used by SampleHighPace (1 = normal odds).</summary>
        public static float SamplePaceBoost = 2.5f;
    }
}
