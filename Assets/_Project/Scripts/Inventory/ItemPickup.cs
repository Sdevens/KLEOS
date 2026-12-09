using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// An item lying in the world. Materials and ammo jump into the pouch of whoever walks over
    /// them; weapons and consumables are taken with E. The host alone decides who gets it.
    /// </summary>
    public class ItemPickup : NetworkBehaviour, IInteractable
    {
        // Ground and obstacles are on the Default layer.
        private const int SolidWorld = 1;

        [SerializeField] private ItemDatabase _database;

        [Header("Walking over materials and ammo")]
        [SerializeField, Min(0.1f)] private float _autoPickupRadius = 1.3f;
        [Tooltip("A fresh drop can't be collected for this long, so you see it land, in seconds.")]
        [SerializeField, Min(0f)] private float _autoPickupDelay = 0.6f;

        private readonly NetworkVariable<ItemStack> _contents = new NetworkVariable<ItemStack>();

        // Where it was thrown from, so every screen can show it flying to where it landed.
        private readonly NetworkVariable<Vector3> _tossedFrom = new NetworkVariable<Vector3>();

        private ItemStack _startContents;
        private Vector3 _startTossedFrom;
        private PlayerInventory _dropper;
        private float _readyTime;

        /// <summary>Raised on every computer when the contents are known or change.</summary>
        public event Action Changed;

        public ItemDefinition Item => _database.Get(_contents.Value.ItemId);

        public int Count => _contents.Value.Count;

        public Vector3 TossedFrom => _tossedFrom.Value;

        /// <summary>True while this is what the local player's E key would take.</summary>
        public bool IsHighlighted { get; private set; }

        public Transform Transform => transform;

        public bool CanInteract => IsSpawned && Item != null && Item.UsesHotbar && Count > 0;

        /// <summary>Host only: puts a new pickup on the ground near a point.</summary>
        /// <param name="from">Where it is dropped from, such as the player's feet.</param>
        /// <param name="to">Where it should land. A wall in the way keeps it at the start.</param>
        /// <param name="dropper">Who threw it away; they don't collect it again until they step off.</param>
        public static void Spawn(ItemPickup prefab, ItemStack stack, Vector3 from, Vector3 to,
            PlayerInventory dropper = null)
        {
            Vector3 hand = from + Vector3.up * 1.1f;
            if (Physics.Linecast(from + Vector3.up, to + Vector3.up, SolidWorld, QueryTriggerInteraction.Ignore))
            {
                to = from;
            }

            if (Physics.Raycast(to + Vector3.up, Vector3.down, out RaycastHit ground, 20f, SolidWorld,
                    QueryTriggerInteraction.Ignore))
            {
                to = ground.point;
            }

            ItemPickup pickup = Instantiate(prefab, to, Quaternion.identity);
            pickup._startContents = stack;
            pickup._startTossedFrom = hand;
            pickup._dropper = dropper;
            pickup.NetworkObject.Spawn(true);
        }

        /// <summary>Host only: spreads several stacks in an arc around a point.</summary>
        public static void Scatter(ItemPickup prefab, IReadOnlyList<ItemStack> stacks, Vector3 center,
            Vector3 forward, float radius, float arc)
        {
            for (int i = 0; i < stacks.Count; i++)
            {
                float angle = arc * ((i + 0.5f) / stacks.Count - 0.5f);
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) * forward * radius;
                Spawn(prefab, stacks[i], center, center + offset);
            }
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _contents.Value = _startContents;
                _tossedFrom.Value = _startTossedFrom;
                _readyTime = Time.time + _autoPickupDelay;
            }

            _contents.OnValueChanged += HandleContentsChanged;
            PlayerInteractor.Register(this);
            Changed?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            _contents.OnValueChanged -= HandleContentsChanged;
            PlayerInteractor.Unregister(this);
        }

        public override void OnDestroy()
        {
            PlayerInteractor.Unregister(this);
            base.OnDestroy();
        }

        /// <summary>Nobody can carry two of the same weapon.</summary>
        public bool IsAvailableTo(PlayerInventory player)
        {
            return Item == null || Item.Type != ItemType.Weapon || player.GetTotal(Item) == 0;
        }

        public string GetPrompt(PlayerInventory player)
        {
            if (!IsAvailableTo(player))
            {
                return $"Pick up {Item.DisplayName}";
            }

            if (player.HasRoom(Item))
            {
                return $"Pick up {Item.DisplayName}";
            }

            PlayerHotbar hotbar = player.GetComponent<PlayerHotbar>();
            return $"Swap {hotbar.HeldItem.DisplayName} for {Item.DisplayName}";
        }

        public string GetDetails(PlayerInventory player)
        {
            if (!IsAvailableTo(player))
            {
                return "You already have this weapon.";
            }

            return player.HasRoom(Item) ? Item.Description : "Hotbar full. The item in your hand is dropped.";
        }

        public void SetHighlighted(bool isHighlighted)
        {
            IsHighlighted = isHighlighted;
        }

        /// <summary>Host only: someone pressed E on this.</summary>
        public void Interact(PlayerInventory player)
        {
            if (!CanInteract || !IsAvailableTo(player))
            {
                return;
            }

            if (player.HasRoom(Item))
            {
                GiveTo(player);
            }
            else
            {
                int slot = player.GetComponent<PlayerHotbar>().SelectedSlot;
                Remove(player.SwapIntoSlot(slot, Item, Count));
            }
        }

        // Host only: checks whether anyone is standing on a material or ammo.
        private void Update()
        {
            if (!IsSpawned || !IsServer || Time.time < _readyTime || Item == null || Item.UsesHotbar)
            {
                return;
            }

            // Once whoever dropped this has stepped away, they may collect it like anyone else.
            if (_dropper != null && !IsWalkedOverBy(_dropper.Position))
            {
                _dropper = null;
            }

            foreach (PlayerInventory player in PlayerInventory.All)
            {
                // Giving may remove this pickup, so stop at the first player who takes some.
                if (player != _dropper && !player.IsLocked && IsWalkedOverBy(player.Position) && GiveTo(player))
                {
                    return;
                }
            }
        }

        private bool IsWalkedOverBy(Vector3 feet)
        {
            Vector3 offset = feet - transform.position;
            float height = Mathf.Abs(offset.y);
            offset.y = 0f;
            return height < 1.5f && offset.sqrMagnitude <= _autoPickupRadius * _autoPickupRadius &&
                !Physics.Linecast(feet + Vector3.up * 0.5f, transform.position + Vector3.up * 0.5f, SolidWorld,
                    QueryTriggerInteraction.Ignore);
        }

        // Host only. Whatever doesn't fit stays on the ground.
        private bool GiveTo(PlayerInventory player)
        {
            int added = player.Add(Item, Count);
            Remove(added);
            return added > 0;
        }

        // Host only.
        private void Remove(int count)
        {
            if (count <= 0)
            {
                return;
            }

            ItemStack stack = _contents.Value;
            stack.Count -= (ushort)count;
            _contents.Value = stack;
            if (stack.Count == 0)
            {
                NetworkObject.Despawn();
            }
        }

        private void HandleContentsChanged(ItemStack previous, ItemStack current)
        {
            Changed?.Invoke();
        }
    }
}
