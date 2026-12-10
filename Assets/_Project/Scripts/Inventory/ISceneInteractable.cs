namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Something usable with E that is not a network object: it is built the same way on every computer (challenge
    /// props such as a well, a valve or a mirror) and is found by a number that is the same everywhere. Its
    /// <see cref="IInteractable.NetworkObject"/> is null; <see cref="PlayerInteractor"/> sends the number instead.
    /// </summary>
    public interface ISceneInteractable : IInteractable
    {
        /// <summary>The same on every computer, and unique among scene interactables.</summary>
        int InteractId { get; }
    }
}
