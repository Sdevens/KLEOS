using System.Collections.Generic;
using SurvivalGame.Inventory;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Loot
{
    /// <summary>
    /// A chest opened with E, once per match. The host rolls its loot table and throws the
    /// results out in front of it.
    /// </summary>
    public class LootChest : NetworkBehaviour, IInteractable
    {
        [SerializeField] private LootTable _table;
        [Tooltip("If any are listed, the chest gives one of these at random instead of rolling the loot table.")]
        [SerializeField] private StarterKit[] _kits;
        [Tooltip("Also given with a kit.")]
        [SerializeField] private ItemAmount[] _kitExtras;
        [SerializeField] private ItemDatabase _database;
        [SerializeField] private ItemPickup _pickupPrefab;

        [Header("Where the loot lands")]
        [SerializeField, Min(0.5f)] private float _dropRadius = 1.5f;
        [Tooltip("Width of the fan of loot in front of the chest, in degrees.")]
        [SerializeField, Range(10f, 360f)] private float _dropArc = 150f;

        [Header("Looks")]
        [Tooltip("Pivot at the back edge of the lid.")]
        [SerializeField] private Transform _lid;
        [SerializeField] private float _openAngle = -110f;
        [SerializeField, Min(1f)] private float _openSpeed = 300f;
        [Tooltip("Grows while the chest is the thing E would open.")]
        [SerializeField] private Transform _latch;
        [SerializeField, Min(1f)] private float _highlightScale = 1.5f;

        private static readonly List<LootChest> ActiveChests = new List<LootChest>();

        private readonly NetworkVariable<bool> _isOpen = new NetworkVariable<bool>();

        private float _lidAngle;
        private Vector3 _latchScale;

        public static IReadOnlyList<LootChest> All => ActiveChests;

        public Transform Transform => transform;

        public bool CanInteract => IsSpawned && !_isOpen.Value;

        private void Awake()
        {
            _latchScale = _latch.localScale;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _isOpen.Value = false;
            }

            // Someone joining late sees an opened chest already open.
            SetLid(_isOpen.Value ? _openAngle : 0f);
            PlayerInteractor.Register(this);
            ActiveChests.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            ActiveChests.Remove(this);
            PlayerInteractor.Unregister(this);
        }

        public override void OnDestroy()
        {
            ActiveChests.Remove(this);
            PlayerInteractor.Unregister(this);
            base.OnDestroy();
        }

        public bool IsAvailableTo(PlayerInventory player)
        {
            return true;
        }

        public string GetPrompt(PlayerInventory player)
        {
            return "Open chest";
        }

        public string GetDetails(PlayerInventory player)
        {
            return "Opens once. Its loot spills out in front.";
        }

        public void SetHighlighted(bool isHighlighted)
        {
            _latch.localScale = isHighlighted ? _latchScale * _highlightScale : _latchScale;
        }

        /// <summary>Host only.</summary>
        public void Interact(PlayerInventory player)
        {
            if (!IsServer || !CanInteract)
            {
                return;
            }

            _isOpen.Value = true;
            SurvivalGame.Economy.PlayerCredits credits = player.GetComponent<SurvivalGame.Economy.PlayerCredits>();
            if (credits != null)
            {
                credits.ServerAdd(SurvivalGame.Economy.CreditRewards.Chest, "Chest");
            }

            // Start just in front, so the chest itself doesn't count as a wall in the way.
            ItemPickup.Scatter(_pickupPrefab, RollContents(), transform.position + transform.forward * 0.8f,
                transform.forward, _dropRadius, _dropArc);
        }

        // Host only.
        private List<ItemStack> RollContents()
        {
            if (_kits == null || _kits.Length == 0)
            {
                return _table.Roll(_database);
            }

            List<ItemStack> stacks = new List<ItemStack>();
            StarterKit kit = _kits[Random.Range(0, _kits.Length)];
            foreach (ItemDefinition item in kit.Items)
            {
                stacks.Add(new ItemStack(_database.GetId(item), 1));
            }

            foreach (ItemAmount extra in _kitExtras)
            {
                stacks.Add(new ItemStack(_database.GetId(extra.Item), extra.Count));
            }

            return stacks;
        }

        /// <summary>Host only: shuts the lid again for a new round.</summary>
        public void Close()
        {
            if (IsServer)
            {
                _isOpen.Value = false;
            }
        }

        private void Update()
        {
            float target = IsSpawned && _isOpen.Value ? _openAngle : 0f;
            if (!Mathf.Approximately(_lidAngle, target))
            {
                if (_lidAngle == 0f && target > 0f)
                {
                    SurvivalGame.Audio.Sfx.Play("sfx_chest_open", transform.position + Vector3.up * 0.5f);
                }

                SetLid(Mathf.MoveTowards(_lidAngle, target, _openSpeed * Time.deltaTime));
            }
        }

        private void SetLid(float angle)
        {
            _lidAngle = angle;
            _lid.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }
    }
}
