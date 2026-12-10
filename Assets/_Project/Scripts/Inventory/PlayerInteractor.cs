using System.Collections.Generic;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// The E key. The owner's computer picks the nearest usable thing and asks the host to use
    /// it; the host checks it is really within reach and does it. If two players press E on the
    /// same item, the host handles one first and the second finds it gone.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerLook))]
    [RequireComponent(typeof(PlayerControls))]
    public class PlayerInteractor : NetworkBehaviour
    {
        private static readonly List<IInteractable> Interactables = new List<IInteractable>();

        [Tooltip("How close something must be to use it, in meters.")]
        [SerializeField, Min(0.5f)] private float _range = 2.5f;
        [Tooltip("Extra reach the host allows, because it sees players slightly late.")]
        [SerializeField, Min(0f)] private float _rangeTolerance = 1f;
        [Tooltip("How strongly facing something beats being nearer to it, when choosing what E uses.")]
        [SerializeField, Min(0f)] private float _facingWeight = 2f;
        [Tooltip("What you can't reach through.")]
        [SerializeField] private LayerMask _wallMask = 1;

        private PlayerInventory _inventory;
        private PlayerLook _look;
        private PlayerControls _controls;
        private PlayerIdentity _identity;

        /// <summary>Owner only: what E would use right now, or null.</summary>
        public IInteractable Target { get; private set; }

        /// <summary>Everything in the world that can be used.</summary>
        public static IReadOnlyList<IInteractable> All => Interactables;

        public float Range => _range;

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
            _controls = GetComponent<PlayerControls>();
            _identity = GetComponent<PlayerIdentity>();
        }

        public override void OnNetworkDespawn()
        {
            SetTarget(null);
        }

        private void Update()
        {
            // Bots call Use directly, so they never light up things on your screen.
            if (!IsSpawned || !_identity.IsLocalHuman)
            {
                return;
            }

            SetTarget(_look.HasControl ? FindBest() : null);
            if (Target != null && _controls.Interact.WasPressedThisFrame && Target.IsAvailableTo(_inventory))
            {
                Use(Target);
            }
        }

        /// <summary>Owner only: asks the host to use something.</summary>
        public void Use(IInteractable target)
        {
            if (!IsOwner || target == null)
            {
                return;
            }

            if (target is ISceneInteractable scene)
            {
                InteractSceneRpc(scene.InteractId);
            }
            else
            {
                InteractRpc(target.NetworkObject);
            }
        }

        private void SetTarget(IInteractable target)
        {
            if (target == Target)
            {
                return;
            }

            // The old one may have been picked up and destroyed.
            if (Target as Object != null)
            {
                Target.SetHighlighted(false);
            }

            Target = target;
            Target?.SetHighlighted(true);
        }

        // Of everything within reach, prefers what the player is facing.
        private IInteractable FindBest()
        {
            IInteractable best = null;
            float bestScore = float.MaxValue;

            foreach (IInteractable candidate in Interactables)
            {
                Vector3 offset = candidate.Transform.position - transform.position;
                if (offset.sqrMagnitude > _range * _range || !candidate.CanInteract)
                {
                    continue;
                }

                Vector3 flat = new Vector3(offset.x, 0f, offset.z);
                float score = flat.magnitude + (1f - Vector3.Dot(transform.forward, flat.normalized)) * _facingWeight;
                // Something unusable never hides something usable beside it.
                if (!candidate.IsAvailableTo(_inventory))
                {
                    score += _range + _facingWeight * 2f;
                }

                if (score < bestScore && CanReach(candidate.Transform, transform.position))
                {
                    best = candidate;
                    bestScore = score;
                }
            }

            return best;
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

        // A prop built on every computer: found by its number, then checked like any other use.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void InteractSceneRpc(int id)
        {
            if (_inventory.IsLocked)
            {
                return;
            }

            foreach (IInteractable candidate in Interactables)
            {
                if (candidate is ISceneInteractable scene && scene.InteractId == id)
                {
                    float reach = _range + _rangeTolerance;
                    Vector3 feet = _inventory.Position;
                    if (scene.CanInteract && (scene.Transform.position - feet).sqrMagnitude <= reach * reach &&
                        CanReach(scene.Transform, feet))
                    {
                        scene.Interact(_inventory);
                    }

                    return;
                }
            }
        }

        private bool CanReach(Transform target, Vector3 feet)
        {
            return !Physics.Linecast(feet + Vector3.up, target.position + Vector3.up * 0.4f, out RaycastHit hit,
                _wallMask, QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(target);
        }
    }
}
