using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// "E  Open chest" and similar, shown while something usable is within reach.
    /// </summary>
    public class InteractionPromptHud : MonoBehaviour
    {
        [SerializeField] private Text _text;

        private PlayerInteractor _interactor;
        private PlayerInventory _inventory;
        private Health _health;

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
        }

        private void Attach(LocalPlayer player)
        {
            _interactor = player.Interactor;
            _inventory = player.Inventory;
            _health = player.Health;
        }

        private void Detach()
        {
            _interactor = null;

            // May already be gone if the whole scene is closing.
            if (_text != null)
            {
                _text.text = string.Empty;
            }
        }

        private void LateUpdate()
        {
            if (_interactor == null)
            {
                _text.text = string.Empty;
                return;
            }

            IInteractable target = _health.IsDead ? null : _interactor.Target;

            // A pickup can vanish between choosing it and drawing the words.
            _text.text = target != null && target.CanInteract ? target.GetPrompt(_inventory) : string.Empty;
        }
    }
}
