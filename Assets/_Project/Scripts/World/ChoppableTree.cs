using System;
using System.Collections.Generic;
using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// A tree that only the wood axe can hurt (any swing). A few chops fell it; it drops Wood on the
    /// ground and grows back after a while. The host keeps its health and decides everything;
    /// every screen is told only whether it is standing.
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    public class ChoppableTree : HitTarget, IChoppable
    {
        [SerializeField, Min(1f)] private float _maxHealth = 100f;
        [Tooltip("How long a felled tree stays gone, in seconds.")]
        [SerializeField, Min(1f)] private float _respawnSeconds = 60f;

        [Header("Wood dropped")]
        [SerializeField] private ItemDatabase _database;
        [SerializeField] private ItemDefinition _wood;
        [SerializeField] private ItemPickup _pickupPrefab;
        [Tooltip("How many separate piles of wood land on the ground.")]
        [SerializeField, Min(1)] private int _piles = 2;
        [SerializeField, Min(1)] private int _woodPerPile = 3;
        [Tooltip("How far from the trunk the piles land, in meters.")]
        [SerializeField, Min(0.5f)] private float _dropRadius = 1.6f;

        private static readonly List<ChoppableTree> ActiveTrees = new List<ChoppableTree>();

        private readonly NetworkVariable<bool> _isFelled = new NetworkVariable<bool>();

        private CapsuleCollider _collider;
        private float _health;
        private float _regrowAt;

        /// <summary>Every tree in the game.</summary>
        public static IReadOnlyList<ChoppableTree> All => ActiveTrees;

        /// <summary>Raised on every computer when this tree is hit by a chop.</summary>
        public event Action Struck;

        public bool IsFelled => _isFelled.Value;

        public bool CanBeChopped => IsSpawned && !_isFelled.Value;

        public override float Radius => _collider.radius;

        public override float Height => _collider.height;

        private void Awake()
        {
            _collider = GetComponent<CapsuleCollider>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            if (IsServer)
            {
                _health = _maxHealth;
            }

            _isFelled.OnValueChanged += HandleFelledChanged;
            _collider.enabled = !_isFelled.Value;
            ActiveTrees.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            _isFelled.OnValueChanged -= HandleFelledChanged;
            ActiveTrees.Remove(this);
            base.OnNetworkDespawn();
        }

        public override void OnDestroy()
        {
            ActiveTrees.Remove(this);
            base.OnDestroy();
        }

        /// <summary>Host only: stands the tree back up at once, for a new round.</summary>
        public void Regrow()
        {
            if (IsServer && IsSpawned)
            {
                _health = _maxHealth;
                _isFelled.Value = false;
            }
        }

        private void Update()
        {
            if (IsSpawned && IsServer && _isFelled.Value && Time.time >= _regrowAt)
            {
                _health = _maxHealth;
                _isFelled.Value = false;
            }
        }

        public override HitOutcome ReceiveHit(in HitInfo hit, out float damageDealt)
        {
            damageDealt = 0f;
            if (_isFelled.Value)
            {
                return HitOutcome.Ignored;
            }

            // Anything that touches a standing tree is stopped by it, so swings never pass through.
            // Only the axe (any of its swings) does damage.
            if (!hit.Chops)
            {
                return HitOutcome.Hit;
            }

            _health -= hit.TreeDamage;
            if (_health <= 0f)
            {
                Fell();
            }

            return HitOutcome.Hit;
        }

        public override HitOutcome GuessOutcome(in HitInfo hit)
        {
            return _isFelled.Value ? HitOutcome.Ignored : HitOutcome.Hit;
        }

        public override void ShowHit(HitOutcome outcome, float damage, Vector3 direction, bool isHeadshot = false)
        {
            Struck?.Invoke();
            SurvivalGame.Audio.Sfx.Play("sfx_axe_chop", transform.position + Vector3.up * 1.2f);
        }

        // Host only.
        private void Fell()
        {
            _isFelled.Value = true;
            _regrowAt = Time.time + _respawnSeconds;

            int woodId = _database.GetId(_wood);
            if (woodId == 0)
            {
                return;
            }

            // Piles spread around the trunk, each landing a little way off.
            float start = UnityEngine.Random.value * 360f;
            for (int i = 0; i < _piles; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, start + 360f * i / _piles, 0f) * Vector3.forward * _dropRadius;
                ItemPickup.Spawn(_pickupPrefab, new ItemStack((ushort)woodId, _woodPerPile),
                    transform.position + Vector3.up * 0.5f, transform.position + offset);
            }
        }

        private void HandleFelledChanged(bool previous, bool current)
        {
            // A felled tree can be walked through; a regrown one is solid again.
            _collider.enabled = !current;
            if (current && !previous)
            {
                SurvivalGame.Audio.Sfx.Play("sfx_tree_fall", transform.position + Vector3.up * 2f);
            }
        }
    }
}
