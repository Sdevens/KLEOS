namespace SurvivalGame.AI
{
    /// <summary>
    /// What a mob is doing. The host decides; every computer animates it.
    /// </summary>
    public enum MobState : byte
    {
        /// <summary>Standing around or wandering near home.</summary>
        Idle,
        Chase,
        Attack,
        Stagger,
        Dead,
    }
}
