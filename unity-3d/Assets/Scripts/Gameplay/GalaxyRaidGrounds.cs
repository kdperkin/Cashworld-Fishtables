using System.Collections.Generic;

namespace FishShooter.Gameplay
{
    /// <summary>
    /// One fishing ground: its cannon multiplier ladder, fish mix and bosses.
    /// Read-only reference data. The server decides every payout; this only shows the choices.
    /// Ladders come from docs/GALAXY_RAID_GROUNDS_AND_SKILLS.md and are not yet verified against the server limits.
    /// </summary>
    public sealed class FishingGround
    {
        public string Id;
        public string Name;
        public int[] Ladder;        // cannon multipliers, lowest to highest
        public string[] FishMix;    // CharacterDef ids that appear here
        public string[] Bosses;     // CharacterDef ids of the bosses on this ground (empty if none)
    }

    public static class GalaxyRaidGrounds
    {
        public static readonly FishingGround[] All =
        {
            new FishingGround
            {
                Id = "beach", Name = "Newbie Beach",
                Ladder = new[] { 1, 2, 3, 5 },
                FishMix = new[] { "RocketFish", "MeteorFish", "StarJelly", "MoonPuffer", "CosmicSeahorse", "PurpleStarfish" },
                Bosses = new string[0],
            },
            new FishingGround
            {
                Id = "deep", Name = "Deep Sea Giants",
                Ladder = new[] { 5, 10, 20, 50 },
                FishMix = new[] { "CometLobster", "ConstellationFish", "NebulaOctopus", "PulsarLanternfish", "NebulaTurtle", "SpaceFlamingo", "LunarRay", "StarShark", "CosmicOrca" },
                Bosses = new[] { "GalaxyWhale" },
            },
            new FishingGround
            {
                Id = "ghost", Name = "Ghost Captain",
                Ladder = new[] { 10, 25, 50, 100 },
                FishMix = new[] { "CosmicOrca", "GalaxyWhale", "StarShark", "LunarRay", "Astronaut", "CosmicSpaceship" },
                Bosses = new[] { "EmperorStarCrab", "ThunderDragon" },
            },
        };

        private static readonly Dictionary<string, FishingGround> _byId = BuildIndex();

        private static Dictionary<string, FishingGround> BuildIndex()
        {
            var d = new Dictionary<string, FishingGround>();
            foreach (var g in All) d[g.Id] = g;
            return d;
        }

        public static FishingGround Get(string id) => id != null && _byId.TryGetValue(id, out var g) ? g : null;

        /// <summary>The highest ladder step the player can afford, or the lowest step if none is affordable.</summary>
        public static int HighestAffordable(FishingGround g, long pointsBalance, long betPoints)
        {
            int best = g.Ladder[0];
            foreach (var m in g.Ladder)
                if (pointsBalance >= betPoints * m) best = m;
            return best;
        }
    }
}
