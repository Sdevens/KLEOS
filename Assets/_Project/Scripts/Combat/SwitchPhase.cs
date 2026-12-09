namespace SurvivalGame.Combat
{
    /// <summary>Where a weapon switch is: putting the old weapon away, then drawing the new one.</summary>
    public enum SwitchPhase : byte
    {
        None,
        Stow,
        Draw,
    }
}
