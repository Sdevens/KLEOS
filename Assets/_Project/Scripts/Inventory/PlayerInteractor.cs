using System.Collections.Generic;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// The E key. The owner's computer picks the nearest usable thing and asks the host to use
    /// it; the host checks it is really within reach and does it. If two players press E on the
    /// same item, the host handles one first and the second finds it gone.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerLook))]
    public class PlayerInteractor : NetworkBehaviour
    {
        private static readonly List<IInteractable> Interactables = new List<IInteractable>();

        [SerializeField] private InputActionAsset _inputActions;
        [Tooltip("How close something must be to use it, in meters.")]
        [SerializeField, Min(0.5f)] private float _range = 2.5f;
        [Tooltip("Extra reach the host allows, because it sees players slightly late.")]
        [SerializeField, Min(0f)] private float _rangeTolerance = 1f;
        [Tooltip("What you can't reach through.")]
        [SerializeField] private LayerMask _wallMask = 1;

        private PlayerInventory _inventory;
        private PlayerLook _look;
        private InputAction _interactAction;

        /// <summary>Owner only: what E would use right now, or null.</summary>
        public IInteractable Target { get; private set; }

        public static void Register(IInteractable interactable)
        {
            Interactables.Add(interactable);
        }

        public static void Unregister(IInteractable interactable)
        {
            Interactables.Remove(interactable);
        }

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _look = GetComponent<PlayerLook>();
            _interactAction = _inputActions.FindAction("Player/Interact", true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                _interactAction.Enable();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner)
            {
                _interactAction.Disable();
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            Target = _look.HasControl ? FindNearest() : null;
            if (Target != null && _interactAction.WasPressedThisFrame())
            {
                Use(Target);
            }
        }

        /// <summary>Owner only: asks the host to use something.</summary>
        public void Use(IInteractable target)
        {
            if (IsOwner)
            {
                InteractRpc(target.NetworkObject);
            }
        }

        private IInteractable FindNearest()
        {
            IInteractable nearest = null;
            float best = _range * _range;

            foreach (IInteractable candidate in Interactables)
            {
                float distance = (candidate.Transform.position - transform.position).sqrMagnitude;
                if (distance <= best && candidate.CanInteract && CanReach(candidate.Transform, transform.position))
                {
                    nearest = candidate;
                    best = distance;
                }
            }

            return nearest;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void InteractRpc(NetworkObjectReference reference)
        {
            if (_inventory.IsLocked || !reference.TryGet(out NetworkObject target) ||
                !target.TryGetComponent(out IInteractable interactable) || !interactable.CanInteract)
            {
                return;
            }

            float reach = _range + _rangeTolerance;
            Vector3 feet = _inventory.Position;
            if ((interactable.Transform.position - feet).sqrMagnitude <= reach * reach &&
                CanReach(interactable.Transform, feet))
            {
                interactable.Interact(_inventory);
            }
        }

        private bool CanReach(Transform target, Vector3 feet)
        {
            return !Physics.Linecast(feet + Vector3.up, target.position + Vector3.up * 0.4f, out RaycastHit hit,
                _wallMask, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(target);
        }
    }
}
