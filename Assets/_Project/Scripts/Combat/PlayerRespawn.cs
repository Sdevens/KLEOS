using System.Collections;
using SurvivalGame.Inventory;
using SurvivalGame.Networking;
using SurvivalGame.Player;
using SurvivalGame.SurvivalStats;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Brings a character back to full strength. In the lobby the dead return after a few
    /// seconds, for practice; during a round the match turns that off, so death is final.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(Stamina))]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(PlayerCombat))]
    [RequireComponent(typeof(PlayerHitTarget))]
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerHotbar))]
    [RequireComponent(typeof(PlayerConsumables))]
    [RequireComponent(typeof(PlayerIdentity))]
    public class PlayerRespawn : NetworkBehaviour
    {
        // The body moves slightly before standing up, so nobody sees it get up where it died.
        private const float MoveLeadTime = 0.25f;

        [Tooltip("How long a dead player waits in the lobby before returning, in seconds.")]
        [SerializeField, Min(0.5f)] private float _respawnDelay = 5f;
        [Tooltip("How long a player can't be hurt after respawning, in seconds.")]
        [SerializeField, Min(0f)] private float _spawnProtection = 1f;

        private Health _health;
        private Stamina _stamina;
        private PlayerController _controller;
        private PlayerCombat _combat;
        private PlayerHitTarget _hitTarget;
        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private PlayerConsumables _consumables;
        private PlayerIdentity _identity;
        private bool _wasDead;

        /// <summary>Host only: whether this player comes back by themselves after dying.</summary>
        public bool AutoRespawn { get; set; } = true;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _stamina = GetComponent<Stamina>();
            _controller = GetComponent<PlayerController>();
            _combat = GetComponent<PlayerCombat>();
            _hitTarget = GetComponent<PlayerHitTarget>();
            _inventory = GetComponent<PlayerInventory>();
            _hotbar = GetComponent<PlayerHotbar>();
            _consumables = GetComponent<PlayerConsumables>();
            _identity = GetComponent<PlayerIdentity>();
        }

        /// <summary>Host only: puts this player somewhere, alive and with only the starting items.</summary>
        public void Revive(Vector3 position, Quaternion rotation)
        {
            if (!IsServer)
            {
                return;
            }

            StopAllCoroutines();
            TeleportRpc(position, rotation);
            Restore();
        }

        /// <summary>Host only: moves this player without healing or resetting anything.</summary>
        public void Relocate(Vector3 position, Quaternion rotation)
        {
            if (IsServer)
            {
                TeleportRpc(position, rotation);
            }
        }

        private void Update()
        {
            if (!IsSpawned || _health.IsDead == _wasDead)
            {
                return;
            }

            _wasDead = _health.IsDead;

            // Others can walk over a body.
            _controller.SetSolid(!_wasDead);

            if (_wasDead && IsServer && AutoRespawn)
            {
                StartCoroutine(RespawnAfterDelay());
            }
        }

        private IEnumerator RespawnAfterDelay()
        {
            yield return new WaitForSeconds(_respawnDelay - MoveLeadTime);

            PlayerSpawner spawner = NetworkManager.GetComponent<PlayerSpawner>();
            spawner.GetSpawnPoint(_identity.Slot, out Vector3 position, out Quaternion rotation);
            TeleportRpc(position, rotation);

            yield return new WaitForSeconds(MoveLeadTime);

            Restore();
        }

        // Host only.
        private void Restore()
        {
            _hitTarget.Protect(_spawnProtection);
            _combat.ResetAction();
            _consumables.Clear();
            _stamina.RestoreFull();
            _inventory.GiveStartingItems();
            _hotbar.ResetSelection();
            _health.RestoreFull();
            _inventory.IsLocked = false;
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void TeleportRpc(Vector3 position, Quaternion rotation)
        {
            _controller.Teleport(position, rotation);
        }
    }
}
