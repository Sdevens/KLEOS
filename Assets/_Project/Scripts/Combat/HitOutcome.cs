namespace SurvivalGame.Combat
{
    /// <summary>
    /// What happened when a blade touched a target.
    /// </summary>
    public enum HitOutcome : byte
    {
        /// <summary>No effect: dodged, dead or just respawned.</summary>
        Ignored,
        Hit,
        Blocked,
        GuardBroken,
        Parried,
    }
}
