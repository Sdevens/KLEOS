using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The box with an E key, shown while something usable is within reach: what E will do, and
    /// a line about the item.
    /// </summary>
    public class InteractionPromptHud : MonoBehaviour
    {
        [Tooltip("The visible box. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private GameObject _box;
        [SerializeField] private Text _title;
        [SerializeField] private Text _details;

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
            if (_box != null)
            {
                _box.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            IInteractable target = _interactor != null && !_health.IsDead ? _interactor.Target : null;

            // A pickup can vanish between choosing it and drawing the words.
            bool isShown = target as Object != null && target.CanInteract;
            _box.SetActive(isShown);
            if (!isShown)
            {
                return;
            }

            _title.text = target.GetPrompt(_inventory);
            _details.text = target.GetDetails(_inventory);
        }
    }
}
