namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Anything that stops a new weapon being chosen for a moment, such as a weapon still being
    /// drawn. Unlike <see cref="IWeaponSwitchBlocker"/> it does not stop the inventory being edited.
    /// </summary>
    public interface IWeaponSelectBlocker
    {
        /// <summary>Tolerance forgives requests that arrive slightly early because of lag, in seconds.</summary>
        bool BlocksWeaponSelect(float tolerance);
    }
}
