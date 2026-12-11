using System;
using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Crafting
{
    /// <summary>
    /// Crafting for one character. The owner asks to craft what two slots hold; the host checks
    /// the recipe and the materials, then the craft takes a short time. During it the character
    /// can walk but can't attack, block, dodge or draw the bow. Being hit, staggered or killed
    /// cancels it and nothing is used up. The materials are taken, and the result given, only when
    /// the craft finishes. Everything that changes is host-run.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(PlayerCombat))]
    public class PlayerCrafting : NetworkBehaviour, IActionLock, IWeaponSwitchBlocker
    {
        [SerializeField] private RecipeBook _book;
        [Tooltip("How long a craft takes, in seconds.")]
        [SerializeField, Min(0.1f)] private float _craftTime = 1.5f;
        [Tooltip("Walking speed during a craft, as a fraction of normal.")]
        [SerializeField, Range(0f, 1f)] private float _moveMultiplier = 0.5f;

        private readonly NetworkVariable<bool> _isCrafting = new NetworkVariable<bool>();

        private PlayerInventory _inventory;
        private Health _health;
        private PlayerCombat _combat;
        private PlayerHotbar _hotbar;
        private SurvivalGame.Characters.CharacterVisuals _visuals;

        // Host only: what is being made.
        private ItemDefinition _itemA;
        private ItemDefinition _itemB;
        private int _countA;
        private int _countB;
        private float _endTime;
        private float _lastHealth;

        // Every computer: when the craft was first seen, for the progress bar.
        private float _startedAt;

        /// <summary>Raised on every computer when a craft starts, finishes or is cancelled.</summary>
        public event Action StateChanged;

        /// <summary>
        /// Owner only: a craft ended. True when the result was made; false when it was refused, cancelled or spoiled
        /// (used by Craft Max to start the next one or stop).
        /// </summary>
        public event Action<bool> Finished;

        public RecipeBook Book => _book;

        public bool IsCrafting => _isCrafting.Value;

        public float CraftTime => _craftTime;

        /// <summary>How far through the craft, from 0 to 1.</summary>
        public float Progress => _isCrafting.Value ? Mathf.Clamp01((Time.time - _startedAt) / _craftTime) : 0f;

        public bool LocksActions => _isCrafting.Value;

        public float MoveMultiplier => _moveMultiplier;

        // Keeps the hands busy: no switching weapons or using a heal mid-craft either.
        public bool BlocksWeaponSwitch(float tolerance)
        {
            return _isCrafting.Value;
        }

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _health = GetComponent<Health>();
            _combat = GetComponent<PlayerCombat>();
            _hotbar = GetComponent<PlayerHotbar>();
            _visuals = GetComponent<SurvivalGame.Characters.CharacterVisuals>();
        }

        public override void OnNetworkSpawn()
        {
            _isCrafting.OnValueChanged += HandleCraftingChanged;
        }

        public override void OnNetworkDespawn()
        {
            _isCrafting.OnValueChanged -= HandleCraftingChanged;
        }

        private void HandleCraftingChanged(bool previous, bool current)
        {
            if (current)
            {
                _startedAt = Time.time;

                // The character bows over the work, for everyone to see.
                if (_visuals != null)
                {
                    _visuals.PlayWork(_craftTime);
                }

                SurvivalGame.Audio.Sfx.Play("sfx_craft_start", transform.position + Vector3.up);
            }

            StateChanged?.Invoke();
        }

        /// <summary>Owner only: asks to craft what the two slots hold.</summary>
        public void RequestCraft(ItemDefinition itemA, int countA, ItemDefinition itemB, int countB)
        {
            if (!IsOwner || _isCrafting.Value)
            {
                return;
            }

            ushort idA = itemA != null ? _inventory.Database.GetId(itemA) : (ushort)0;
            ushort idB = itemB != null ? _inventory.Database.GetId(itemB) : (ushort)0;
            CraftRpc(idA, (ushort)Mathf.Max(0, countA), idB, (ushort)Mathf.Max(0, countB));
        }

        /// <summary>Owner only: stops the craft in progress.</summary>
        public void RequestCancel()
        {
            if (IsOwner && _isCrafting.Value)
            {
                CancelRpc();
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CraftRpc(ushort idA, ushort countA, ushort idB, ushort countB)
        {
            if (_isCrafting.Value)
            {
                return;
            }

            if (_inventory.IsLocked || _health.IsDead || _combat.Action != CombatAction.Idle)
            {
                FinishedRpc(false);
                return;
            }

            ItemDefinition itemA = _inventory.Database.Get(idA);
            ItemDefinition itemB = _inventory.Database.Get(idB);
            if (_book.Find(itemA, countA, itemB, countB, out _, out _) == null || !HasMaterials(itemA, countA, itemB, countB))
            {
                FinishedRpc(false);
                return;
            }

            _itemA = itemA;
            _itemB = itemB;
            _countA = countA;
            _countB = countB;
            _endTime = Time.time + _craftTime;
            _lastHealth = _health.Current;
            _isCrafting.Value = true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CancelRpc()
        {
            if (_isCrafting.Value)
            {
                _isCrafting.Value = false;
                FinishedRpc(false);
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void FinishedRpc(bool made)
        {
            if (made)
            {
                SurvivalGame.Audio.Sfx.Play2D("sfx_craft_done");
            }

            Finished?.Invoke(made);
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || !_isCrafting.Value)
            {
                return;
            }

            // A hit, a stagger or death spoils the work.
            bool wasHurt = _health.Current < _lastHealth - 0.001f;
            _lastHealth = _health.Current;
            if (_health.IsDead || wasHurt || _combat.Action == CombatAction.Staggered)
            {
                _isCrafting.Value = false;
                FinishedRpc(false);
                return;
            }

            if (Time.time >= _endTime)
            {
                Finish();
            }
        }

        // Host only: check everything again, then swap the materials for the result.
        private void Finish()
        {
            _isCrafting.Value = false;

            Recipe recipe = _book.Find(_itemA, _countA, _itemB, _countB, out ItemDefinition result, out int resultCount);
            if (recipe == null || !HasMaterials(_itemA, _countA, _itemB, _countB))
            {
                FinishedRpc(false);
                return;
            }

            // Sharpening swaps the weapon where it is carried (in hand, in the loadout or in the pouch);
            // every other recipe takes its materials from the pouch and puts the result in it.
            bool swapped = false;
            if (recipe.SharpensWeapon)
            {
                ItemDefinition weapon = _itemA != null && _itemA.SharpenedVersion != null ? _itemA : _itemB;
                swapped = _inventory.TrySwapWeapon(weapon, result, _hotbar.SelectedSlot);
                TakeMaterial(_itemA, _countA, weapon);
                TakeMaterial(_itemB, _countB, weapon);
            }
            else
            {
                TakeMaterial(_itemA, _countA, null);
                TakeMaterial(_itemB, _countB, null);
            }

            if (!swapped)
            {
                _inventory.Add(result, resultCount);
            }

            FinishedRpc(true);
        }

        // Takes a material out of the pouch. The weapon being sharpened is skipped: it was swapped already.
        private void TakeMaterial(ItemDefinition item, int count, ItemDefinition skip)
        {
            if (item != null && item != skip)
            {
                _inventory.TryRemove(item, count);
            }
        }

        private bool HasMaterials(ItemDefinition itemA, int countA, ItemDefinition itemB, int countB)
        {
            return (itemA == null || _inventory.CountForCrafting(itemA) >= countA) &&
                (itemB == null || _inventory.CountForCrafting(itemB) >= countB);
        }
    }
}
