namespace SurvivalGame.Combat
{
    /// <summary>
    /// Anything that stops a character attacking, blocking, dodging or drawing the bow for a
    /// while, such as crafting. Walking is not affected. Lets combat ask without knowing about crafting.
    /// </summary>
    public interface IActionLock
    {
        bool LocksActions { get; }

        /// <summary>Walking speed while locked, as a fraction of normal. 1 leaves walking alone.</summary>
        float MoveMultiplier { get; }
    }
}
