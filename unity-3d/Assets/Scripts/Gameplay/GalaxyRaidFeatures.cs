namespace FishShooter.Gameplay
{
    /// <summary>
    /// Switches for the fishing-grounds work (see docs/GALAXY_RAID_GROUNDS_AND_SKILLS.md).
    /// Off by default: with FishingGrounds off, Galaxy Raid plays exactly as before.
    /// Turn it on only when the server supports the ground ladders and skill costs.
    /// </summary>
    public static class GalaxyRaidFeatures
    {
        public static bool FishingGrounds = false;
    }
}
