using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// Something in the world a player can use with the E key, such as a weapon on the ground
    /// or a chest.
    /// </summary>
    public interface IInteractable
    {
        NetworkObject NetworkObject { get; }

        Transform Transform { get; }

        /// <summary>False when there is nothing to do, such as an opened chest.</summary>
        bool CanInteract { get; }

        /// <summary>The words shown on screen when this player is close enough.</summary>
        string GetPrompt(PlayerInventory player);

        /// <summary>A second, smaller line under the prompt.</summary>
        string GetDetails(PlayerInventory player);

        /// <summary>Owner's screen only: shows which thing E would use.</summary>
        void SetHighlighted(bool isHighlighted);

        /// <summary>Host only.</summary>
        void Interact(PlayerInventory player);
    }
}
