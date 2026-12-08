namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Anything on the player that can stop a weapon switch for a moment, such as a swing in progress.
    /// This lets the inventory ask without knowing anything about combat.
    /// </summary>
    public interface IWeaponSwitchBlocker
    {
        /// <summary>Tolerance forgives requests that arrive slightly early because of lag, in seconds.</summary>
        bool BlocksWeaponSwitch(float tolerance);
    }
}
