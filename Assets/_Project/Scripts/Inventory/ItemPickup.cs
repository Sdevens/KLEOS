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

        private ItemStack _startContents;
        private float _readyTime;

        /// <summary>Raised on every computer when the contents are known or change.</summary>
        public event Action Changed;

        public ItemDefinition Item => _database.Get(_contents.Value.ItemId);

        public int Count => _contents.Value.Count;

        public Transform Transform => transform;

        public bool CanInteract => IsSpawned && Item != null && Item.UsesHotbar && Count > 0;

        /// <summary>Host only: puts a new pickup on the ground near a point.</summary>
        /// <param name="from">Where it is dropped from, such as the player's feet.</param>
        /// <param name="to">Where it should land. A wall in the way keeps it at the start.</param>
        public static void Spawn(ItemPickup prefab, ItemStack stack, Vector3 from, Vector3 to)
        {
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

        public string GetPrompt(PlayerInventory player)
        {
            return player.HasRoom(Item)
                ? $"E  Pick up {Item.DisplayName}"
                : "Hotbar full  (Q drops the item in hand)";
        }

        /// <summary>Host only: someone pressed E on this.</summary>
        public void Interact(PlayerInventory player)
        {
            if (CanInteract)
            {
                GiveTo(player);
            }
        }

        // Host only: checks whether anyone is standing on a material or ammo.
        private void Update()
        {
            if (!IsSpawned || !IsServer || Time.time < _readyTime || Item == null || Item.UsesHotbar)
            {
                return;
            }

            foreach (PlayerInventory player in PlayerInventory.All)
            {
                // Giving may remove this pickup, so stop at the first player who takes some.
                if (!player.IsLocked && IsWalkedOverBy(player.Position) && GiveTo(player))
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
            ItemStack stack = _contents.Value;
            int added = player.Add(Item, stack.Count);
            if (added <= 0)
            {
                return false;
            }

            stack.Count -= (ushort)added;
            _contents.Value = stack;
            if (stack.Count == 0)
            {
                NetworkObject.Despawn();
            }

            return true;
        }

        private void HandleContentsChanged(ItemStack previous, ItemStack current)
        {
            Changed?.Invoke();
        }
    }
}
