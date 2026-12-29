using System.Collections.Generic;
using UnityEngine;

namespace FishShooter.Gameplay
{
    public enum OddsLevel { Low, High }
    public enum CharacterTier { Small, Medium, Large, Boss, Special }
    public enum SpecialKind { None, SupernovaBomb, LaserBeam, BreakingDrill, JackpotRoulette, ThunderDragon }
    public enum FishVariant { Normal, Lightning, Vortex }

    /// <summary>How the body moves (drives the CashWorld/SwimLit shader and the swim path).</summary>
    public enum SwimStyle { Fish = 0, Whale = 1, Ray = 2, Jelly = 3, Serpent = 4, Rigid = 5, Crawl = 6, Upright = 7, Tentacle = 8 }

    /// <summary>One character in CashWorld: Galaxy Raid.</summary>
    [System.Serializable]
    public class CharacterDef
    {
        public string Id;
        public string Name;
        public string Model;              // Meshy FBX path. Null until the model is made.
        public string StandIn;            // Character whose model is borrowed until then.
        public Color StandInTint = Color.white;
        public int LowMin, LowMax;        // points (x bet) when Odds Level = LOW
        public int HighMin, HighMax;      // points (x bet) when Odds Level = HIGH
        public bool PowerUp;              // can trigger Awaken Attack multiplier
        public bool Lightning;            // can appear as a Lightning Chain variant
        public bool Vortex;               // can appear as a Vortex variant
        public SpecialKind Special;
        public CharacterTier Tier;
        public int Level;                 // 0 = regular. 1..11 = level boss: arrives on a timer, in this order, then repeats
        public float Weight;              // spawn chance (relative)
        public float ReturnShare = 1f;    // share of the return this character gets, relative to the others.
                                          // 1 = equal share. 2 = twice the share, so it pays out about twice as often.
        public float Size;                // on-screen size (world units)
        public float Speed;
        public float Yaw;                 // turns the model to face its swim direction
        public SwimStyle Motion = SwimStyle.Fish; // body motion of this model
        public Color Glow;

        public int MinPoints(OddsLevel o) => o == OddsLevel.High ? HighMin : LowMin;
        public int MaxPoints(OddsLevel o) => o == OddsLevel.High ? HighMax : LowMax;
        public bool IsBoss => Tier == CharacterTier.Boss;
        public bool IsSpecial => Special != SpecialKind.None;
        public bool IsLevelBoss => Level > 0;
        public bool HasOwnModel => !string.IsNullOrEmpty(Model);
    }

    /// <summary>
    /// The pay table. Point values, odds levels, Power Up bosses, Lightning and Vortex species
    /// follow the Ocean King 3 operator manual (p.06, p.11, p.12), re-themed for the galaxy.
    /// Every value is "points x bet".
    /// </summary>
    public static class GalaxyRaidPaytable
    {
        private const string M = "Assets/characters/";
        private static string Fbx(string stem) => $"{M}{stem}_texture_fbx/{stem}_texture.fbx";

        public static readonly CharacterDef[] All =
        {
            // ---------------- Small (manual: flying fish ... lantern fish) ----------------
            new CharacterDef { Id = "RocketFish",        Name = "Rocket Fish",        Model = Fbx("Meshy_AI_Rocket_Fish_0906010223"),       Yaw = -90, Motion = SwimStyle.Fish, LowMin = 2,  LowMax = 2,  HighMin = 2,  HighMax = 2,  Vortex = true,                    Tier = CharacterTier.Small,  Weight = 1.00f, Size = 4.0f, Speed = 4.8f, Glow = new Color(1.0f, 0.3f, 0.2f) },
            new CharacterDef { Id = "MeteorFish",        Name = "Meteor Fish",        Model = Fbx("Meshy_AI_Meteor_Fish_0906002442"),       Yaw = 0, Motion = SwimStyle.Fish,   LowMin = 3,  LowMax = 3,  HighMin = 3,  HighMax = 3,  Vortex = true, Lightning = true,  Tier = CharacterTier.Small,  Weight = 0.95f, Size = 2.3f, Speed = 4.5f, Glow = new Color(1.0f, 0.4f, 0.1f) },
            new CharacterDef { Id = "StarJelly",         Name = "Star Jelly",         Model = Fbx("Meshy_AI_Star_Jelly_0906010511"),        Yaw = 90, Motion = SwimStyle.Jelly,  LowMin = 4,  LowMax = 4,  HighMin = 4,  HighMax = 4,  Vortex = true, Lightning = true,  Tier = CharacterTier.Small,  Weight = 0.90f, Size = 4.6f, Speed = 3.8f, Glow = new Color(0.9f, 0.2f, 1.0f) },
            new CharacterDef { Id = "MoonPuffer",        Name = "Moon Puffer",        Model = Fbx("Meshy_AI_Moon_Puffer_0906010135"),       Yaw = 90, Motion = SwimStyle.Fish,  LowMin = 5,  LowMax = 5,  HighMin = 5,  HighMax = 5,  Vortex = true, Lightning = true,  Tier = CharacterTier.Small,  Weight = 0.85f, Size = 2.5f, Speed = 3.6f, Glow = new Color(1.0f, 0.8f, 0.2f) },
            new CharacterDef { Id = "CosmicSeahorse",    Name = "Cosmic Seahorse",    Model = Fbx("Meshy_AI_Cosmic_Seahorse_0906010411"),   Yaw = 0, Motion = SwimStyle.Rigid,   LowMin = 6,  LowMax = 6,  HighMin = 6,  HighMax = 6,  Vortex = true, Lightning = true,  Tier = CharacterTier.Small,  Weight = 0.80f, Size = 3.2f, Speed = 3.8f, Glow = new Color(0.2f, 1.0f, 0.9f) },
            new CharacterDef { Id = "PurpleStarfish",    Name = "Purple Starfish",    Model = Fbx("Meshy_AI_Purple_Starfish_0906010443"),   Yaw = 90, Motion = SwimStyle.Rigid,  LowMin = 7,  LowMax = 7,  HighMin = 7,  HighMax = 7,  Vortex = true, Lightning = true,  Tier = CharacterTier.Small,  Weight = 0.75f, Size = 2.6f, Speed = 2.8f, Glow = new Color(0.8f, 0.2f, 0.9f) },
            new CharacterDef { Id = "CometLobster",      Name = "Comet Lobster",      StandIn = "MeteorFish", StandInTint = new Color(1.0f, 0.35f, 0.3f),  LowMin = 8,  LowMax = 8,  HighMin = 8,  HighMax = 8,  Vortex = true, Lightning = true,  Tier = CharacterTier.Medium, Weight = 0.60f, Size = 2.8f, Speed = 3.2f, Glow = new Color(1.0f, 0.3f, 0.2f) },
            new CharacterDef { Id = "ConstellationFish", Name = "Constellation Fish", Model = Fbx("Meshy_AI_Constellation_Fish_0906002945"), Yaw = 0, Motion = SwimStyle.Fish, LowMin = 9,  LowMax = 9,  HighMin = 9,  HighMax = 9,  Vortex = true,                    Tier = CharacterTier.Medium, Weight = 0.55f, Size = 3.0f, Speed = 3.6f, Glow = new Color(0.3f, 0.8f, 1.0f) },
            new CharacterDef { Id = "NebulaOctopus",     Name = "Nebula Octopus",     StandIn = "StarJelly",  StandInTint = new Color(1.0f, 0.45f, 0.7f),  LowMin = 10, LowMax = 10, HighMin = 10, HighMax = 10, Vortex = true, Lightning = true,  Tier = CharacterTier.Medium, Weight = 0.50f, Size = 3.0f, Speed = 2.8f, Glow = new Color(1.0f, 0.3f, 0.6f) },
            new CharacterDef { Id = "PulsarLanternfish", Name = "Pulsar Lanternfish", StandIn = "MoonPuffer", StandInTint = new Color(0.45f, 1.0f, 0.9f), LowMin = 12, LowMax = 12, HighMin = 12, HighMax = 12, Vortex = true,                    Tier = CharacterTier.Medium, Weight = 0.45f, Size = 3.0f, Speed = 3.0f, Glow = new Color(0.3f, 1.0f, 0.9f) },

            // ---------------- Medium / Large ----------------
            new CharacterDef { Id = "NebulaTurtle",      Name = "Nebula Turtle",      Model = Fbx("Meshy_AI_Nebula_Turtle_0906011022"),     Yaw = 0, Motion = SwimStyle.Ray,   LowMin = 15, LowMax = 15, HighMin = 15, HighMax = 15, Vortex = true,                    Tier = CharacterTier.Medium, Weight = 0.38f, Size = 3.4f, Speed = 2.5f, Glow = new Color(0.1f, 1.0f, 0.7f) },
            new CharacterDef { Id = "SpaceFlamingo",     Name = "Space Flamingo",     Model = M + "starfish/Meshy_AI_Space_Flamingo_0906010925_texture_fbx/Meshy_AI_Space_Flamingo_0906010925_texture.fbx", Yaw = 0, Motion = SwimStyle.Rigid, LowMin = 18, LowMax = 18, HighMin = 18, HighMax = 18, Tier = CharacterTier.Medium, Weight = 0.32f, Size = 3.4f, Speed = 3.0f, Glow = new Color(1.0f, 0.4f, 0.8f) },
            new CharacterDef { Id = "LunarRay",          Name = "Lunar Ray",          Model = Fbx("Meshy_AI_Lunar_Ray_0906010936"),         Yaw = 0, Motion = SwimStyle.Ray,   LowMin = 20, LowMax = 20, HighMin = 20, HighMax = 20,                                   Tier = CharacterTier.Large,  Weight = 0.28f, Size = 3.8f, Speed = 3.0f, Glow = new Color(0.6f, 0.3f, 1.0f) },
            new CharacterDef { Id = "Astronaut",         Name = "Jumbo Astronaut",    Model = Fbx("Meshy_AI_Astronaut_0906010908"),         Yaw = 90, Motion = SwimStyle.Rigid,  LowMin = 10, LowMax = 30, HighMin = 20, HighMax = 60,                                   Tier = CharacterTier.Large,  Weight = 0f, Size = 3.6f, Speed = 2.4f, Glow = new Color(0.8f, 0.9f, 1.0f) },
            new CharacterDef { Id = "StarShark",         Name = "Star Shark",         Model = M + "Meshy_AI_Star_Shark_0906011013_texture_fbx 2/Meshy_AI_Star_Shark_0906011013_texture.fbx", Yaw = 0, Motion = SwimStyle.Fish, LowMin = 20, LowMax = 60, HighMin = 30, HighMax = 100, Tier = CharacterTier.Large, Weight = 0.16f, Size = 4.8f, Speed = 3.0f, Glow = new Color(0.1f, 0.6f, 1.0f) },
            new CharacterDef { Id = "CosmicOrca",        Name = "Cosmic Orca",        Model = Fbx("Meshy_AI_Cosmic_Orca_0906002423"),       Yaw = 0, Motion = SwimStyle.Whale,   LowMin = 30, LowMax = 100, HighMin = 60, HighMax = 200,                                 Tier = CharacterTier.Large,  Weight = 0.10f, Size = 6.4f, Speed = 2.6f, Glow = new Color(0.2f, 0.9f, 1.0f) },
            new CharacterDef { Id = "GalaxyWhale",       Name = "Galaxy Whale",       Model = Fbx("Meshy_AI_Galaxy_Whale_0906011034"),      Yaw = 0, Motion = SwimStyle.Whale,   LowMin = 100, LowMax = 100, HighMin = 350, HighMax = 350,                               Tier = CharacterTier.Large,  Weight = 0.05f, Size = 8.0f, Speed = 2.0f, Glow = new Color(0.4f, 0.2f, 1.0f) },

            // ---------------- Special crabs (pay from their attack) ----------------
            new CharacterDef { Id = "SupernovaCrab",     Name = "Supernova Bomb Crab", StandIn = "PurpleStarfish", StandInTint = new Color(1.0f, 0.55f, 0.1f), Special = SpecialKind.SupernovaBomb,   Tier = CharacterTier.Special, Weight = 0.05f, Size = 3.0f, Speed = 2.6f, Glow = new Color(1.0f, 0.5f, 0.1f) },
            new CharacterDef { Id = "LaserCrab",         Name = "Laser Crab",          StandIn = "PurpleStarfish", StandInTint = new Color(1.0f, 0.2f, 0.25f), Special = SpecialKind.LaserBeam,       Tier = CharacterTier.Special, Weight = 0.05f, Size = 3.0f, Speed = 2.6f, Glow = new Color(1.0f, 0.15f, 0.2f) },
            new CharacterDef { Id = "DrillCrab",         Name = "Drill Crab",          StandIn = "PurpleStarfish", StandInTint = new Color(0.6f, 0.75f, 1.0f), Special = SpecialKind.BreakingDrill,   Tier = CharacterTier.Special, Weight = 0.05f, Size = 3.0f, Speed = 2.6f, Glow = new Color(0.5f, 0.7f, 1.0f) },
            new CharacterDef { Id = "JackpotCrab",       Name = "Jackpot Roulette Crab", StandIn = "PurpleStarfish", StandInTint = new Color(0.35f, 1.0f, 0.35f), Special = SpecialKind.JackpotRoulette, Tier = CharacterTier.Special, Weight = 0.04f, Size = 3.0f, Speed = 2.6f, Glow = new Color(0.3f, 1.0f, 0.3f) },

            // ---------------- Power Up bosses ----------------
            new CharacterDef { Id = "StarDragon",        Name = "Flaming Star Dragon", Model = Fbx("Meshy_AI_Star_Dragon_0906011043"),      Yaw = 0, Motion = SwimStyle.Serpent,   LowMin = 100, LowMax = 250, HighMin = 100, HighMax = 800,  PowerUp = true, Tier = CharacterTier.Boss, Weight = 0.030f, Size = 26.0f, Speed = 2.2f, Glow = new Color(1.0f, 0.6f, 0.1f) },
            new CharacterDef { Id = "CosmicSpaceship",   Name = "Fire Star Cruiser",   Model = Fbx("Meshy_AI_Cosmic_Spaceship_Card_0906010451"), Yaw = -90, Motion = SwimStyle.Rigid, LowMin = 100, LowMax = 250, HighMin = 100, HighMax = 800, PowerUp = true, Tier = CharacterTier.Large, Weight = 0.10f, Size = 5.8f, Speed = 2.4f, Glow = new Color(1.0f, 0.85f, 0.3f) },
            new CharacterDef { Id = "CosmicKraken",      Name = "Almighty Cosmic Kraken", StandIn = "StarJelly",   StandInTint = new Color(0.85f, 0.3f, 1.0f), LowMin = 100, LowMax = 500, HighMin = 100, HighMax = 1000, PowerUp = true, Tier = CharacterTier.Boss, Weight = 0.025f, Size = 26.0f, Speed = 1.9f, Glow = new Color(0.8f, 0.2f, 1.0f) },
            // Poseidon (the owner's character). Id kept as EmperorStarCrab so the server pay table is unchanged.
            new CharacterDef { Id = "EmperorStarCrab",   Name = "Poseidon",            Model = Fbx("Meshy_AI_Neptune_s_Golden_Dominion_20261216"), Yaw = 0, Motion = SwimStyle.Rigid, LowMin = 100, LowMax = 500, HighMin = 100, HighMax = 1000, PowerUp = true, Tier = CharacterTier.Boss, Weight = 0.025f, Size = 15.0f, Speed = 1.9f, Glow = new Color(1.0f, 0.75f, 0.1f) },
            new CharacterDef { Id = "VoidMonster",       Name = "Void Monster",        StandIn = "GalaxyWhale",    StandInTint = new Color(0.45f, 0.15f, 0.55f), LowMin = 100, LowMax = 500, HighMin = 100, HighMax = 1000, PowerUp = true, Tier = CharacterTier.Boss, Weight = 0.025f, Size = 26.0f, Speed = 1.8f, Glow = new Color(0.6f, 0.1f, 0.9f) },
            new CharacterDef { Id = "AstroCroc",         Name = "Ancient Astro-Croc",  StandIn = "StarShark",      StandInTint = new Color(0.45f, 0.95f, 0.45f), LowMin = 100, LowMax = 500, HighMin = 100, HighMax = 1000, PowerUp = true, Tier = CharacterTier.Boss, Weight = 0.025f, Size = 26.0f, Speed = 1.9f, Glow = new Color(0.3f, 1.0f, 0.3f) },

            // ---------------- Thunder Dragon (special boss) ----------------
            // ---------------- Level bosses (one every few minutes of play, in this order, then the cycle repeats) ----------------
            // Bigger than every other character, slow, Power Up (level bonus x2 to x5). Pays mirror cashworld-backend/src/galaxy/paytable.js.
            new CharacterDef { Id = "RegalTideOtter",        Name = "Regal Tide Otter",        Level = 1,  Model = Fbx("Meshy_AI_Regal_Tide_Otter_20261216"),         Yaw = 0, Motion = SwimStyle.Upright,   LowMin = 100, LowMax = 200,  HighMin = 100, HighMax = 300,  PowerUp = true, Tier = CharacterTier.Boss, Weight = 0f, Size = 26.0f,  Speed = 1.5f, Glow = new Color(0.3f, 0.6f, 1.0f) },
            new CharacterDef { Id = "NeonTideDolphin",       Name = "Neon Tide Dolphin",       Level = 2,  Model = Fbx("Meshy_AI_Neon_Tide_Dolphin_20261216"),        Yaw = 0, Motion = SwimStyle.Whale,   LowMin = 100, LowMax = 200,  HighMin = 100, HighMax = 300,  PowerUp = true, Tier = CharacterTier.Boss, Weight = 0f, Size = 26.0f,  Speed = 1.7f, Glow = new Color(0.2f, 0.7f, 1.0f) },
            new CharacterDef { Id = "LionfishJackpot",       Name = "Lionfish Jackpot",        Level = 3,  Model = Fbx("Meshy_AI_Lionfish_Jackpot_20261211"),         Yaw = 0, Motion = SwimStyle.Fish,    LowMin = 120, LowMax = 250,  HighMin = 120, HighMax = 400,  PowerUp = true, Tier = CharacterTier.Boss, Weight = 0f, Size = 26.0f,  Speed = 1.5f, Glow = new Color(1.0f, 0.4f, 0.6f) },
            new CharacterDef { Id = "CelestialMedusa",       Name = "Celestial Medusa",        Level = 4,  Model = Fbx("Meshy_AI_Celestial_Medusa_20261216"),         Yaw = 0, Motion = SwimStyle.Jelly,   LowMin = 120, LowMax = 250,  HighMin = 120, HighMax = 400,  PowerUp = true, Tier = CharacterTier.Boss, Weight = 0f, Size = 26.0f,  Speed = 1.2f, Glow = new Color(0.7f, 0.3f, 1.0f) },
            new CharacterDef { Id = "AstralCrownCrab",       Name = "Astral Crown Crab",       Level = 5,  Model = Fbx("Meshy_AI_Astral_Crown_Crab_20261216"),        Yaw = 0, Motion = SwimStyle.Crawl,   LowMin = 150, LowMax = 300,  HighMin = 150, HighMax = 500,  PowerUp = true, Tier = CharacterTier.Boss, Weight = 0f, Size = 26.0f,  Speed = 1.3f, Glow = new Color(0.8f, 0.4f, 1.0f) },
            new CharacterDef { Id = "CyberSharkFrenzy",      Name = "Cyber Shark Frenzy",      Level = 6,  Model = Fbx("Meshy_AI_Cyber_Shark_Frenzy_20261216"),       Yaw = 0, Motion = SwimStyle.Fish,    LowMin = 150, LowMax = 300,  HighMin = 150, HighMax = 500,  PowerUp = true, Tier = CharacterTier.Boss, Weight = 0f, Size = 26.0f,  Speed = 1.8f, Glow = new Color(0.2f, 0.6f, 1.0f) },
            new CharacterDef { Id = "NeonTreasureMermaid",   Name = "Neon Treasure Mermaid",   Level = 7,  Model = Fbx("Meshy_AI_Neon_Treasure_Mermaid_20261216"),    Yaw = 0, Motion = SwimStyle.Upright,   LowMin = 180, LowMax = 400,  HighMin = 180, HighMax = 600,  PowerUp = true, Tier = CharacterTier.Boss, Weight = 0f, Size = 26.0f,  Speed = 1.4f, Glow = new Color(0.9f, 0.3f, 1.0f) },
            new CharacterDef { Id = "CyberKraken",           Name = "Cyber Kraken",            Level = 8,  Model = Fbx("Meshy_AI_Cyber_Kraken_20261216"),             Yaw = 0, Motion = SwimStyle.Tentacle,   LowMin = 200, LowMax = 450,  HighMin = 200, HighMax = 700,  PowerUp = true, Tier = CharacterTier.Boss, Weight = 0f, Size = 26.0f, Speed = 1.2f, Glow = new Color(0.3f, 0.5f, 1.0f) },
            new CharacterDef { Id = "NeptunesGoldenDominion",Name = "Neptune's Golden Dominion",Level = 9, Model = Fbx("Meshy_AI_Neptune_s_Golden_Dominion_20261216"),Yaw = 0, Motion = SwimStyle.Upright,   LowMin = 250, LowMax = 500,  HighMin = 250, HighMax = 800,  PowerUp = true, Tier = CharacterTier.Boss, Weight = 0f, Size = 26.0f, Speed = 1.2f, Glow = new Color(1.0f, 0.8f, 0.2f) },
            new CharacterDef { Id = "NeonAbyssDragon",       Name = "Neon Abyss Dragon",       Level = 10, Model = Fbx("Meshy_AI_Neon_Abyss_Dragon_20261216"),        Yaw = 0, Motion = SwimStyle.Serpent, LowMin = 300, LowMax = 600,  HighMin = 300, HighMax = 1000, PowerUp = true, Tier = CharacterTier.Boss, Weight = 0f, Size = 26.0f, Speed = 1.3f, Glow = new Color(0.6f, 0.2f, 1.0f) },
            new CharacterDef { Id = "ThunderjackLeviathan",  Name = "Thunderjack Leviathan",   Level = 11, Model = Fbx("Meshy_AI_Thunderjack_Leviathan_20261211"),    Yaw = 0, Motion = SwimStyle.Serpent, LowMin = 400, LowMax = 1000, HighMin = 400, HighMax = 1500, PowerUp = true, Tier = CharacterTier.Boss, Weight = 0f, Size = 26.0f, Speed = 1.1f, Glow = new Color(0.4f, 0.9f, 1.0f) },

            new CharacterDef { Id = "ThunderDragon",     Name = "Thunder Nebula Dragon", StandIn = "StarDragon",   StandInTint = new Color(0.45f, 0.85f, 1.0f), Special = SpecialKind.ThunderDragon, Tier = CharacterTier.Boss, Weight = 0.015f, Size = 26.0f, Speed = 1.8f, Glow = new Color(0.3f, 0.8f, 1.0f) },
        };

        private static Dictionary<string, CharacterDef> _byId;

        public static CharacterDef Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_byId == null)
            {
                _byId = new Dictionary<string, CharacterDef>();
                foreach (var d in All) _byId[d.Id] = d;
            }
            return _byId.TryGetValue(id, out var def) ? def : null;
        }

        /// <summary>The model actually used: its own, or its stand-in's until the Meshy model exists.</summary>
        public static CharacterDef ModelSource(CharacterDef d)
        {
            if (d == null || d.HasOwnModel) return d;
            return Get(d.StandIn);
        }
    }
}
