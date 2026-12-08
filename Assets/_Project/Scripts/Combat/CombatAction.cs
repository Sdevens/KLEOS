namespace SurvivalGame.Combat
{
    /// <summary>
    /// What a fighter is doing. They can only do one of these at a time.
    /// </summary>
    public enum CombatAction : byte
    {
        Idle,
        Charging,
        Attacking,
        Blocking,
        Dodging,
        Staggered,
    }
}
