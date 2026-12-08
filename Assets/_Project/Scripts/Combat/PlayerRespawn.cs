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
    /// TEMPORARY, for testing only: brings dead players back after a few seconds.
    /// Will be replaced by "last player standing wins".
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(Stamina))]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(PlayerHitTarget))]
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerHotbar))]
    public class PlayerRespawn : NetworkBehaviour
    {
        // The body moves slightly before standing up, so nobody sees it get up where it died.
        private const float MoveLeadTime = 0.25f;

        [SerializeField, Min(0.5f)] private float _respawnDelay = 5f;
        [Tooltip("How long a player can't be hurt after respawning, in seconds.")]
        [SerializeField, Min(0f)] private float _spawnProtection = 1f;

        private Health _health;
        private Stamina _stamina;
        private PlayerController _controller;
        private PlayerHitTarget _hitTarget;
        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private bool _wasDead;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _stamina = GetComponent<Stamina>();
            _controller = GetComponent<PlayerController>();
            _hitTarget = GetComponent<PlayerHitTarget>();
            _inventory = GetComponent<PlayerInventory>();
            _hotbar = GetComponent<PlayerHotbar>();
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

            if (_wasDead && IsServer)
            {
                StartCoroutine(RespawnAfterDelay());
            }
        }

        private IEnumerator RespawnAfterDelay()
        {
            yield return new WaitForSeconds(_respawnDelay - MoveLeadTime);

            PlayerSpawner spawner = NetworkManager.GetComponent<PlayerSpawner>();
            spawner.GetSpawnPoint(spawner.GetSlot(OwnerClientId), out Vector3 position, out Quaternion rotation);
            TeleportRpc(position, rotation);

            yield return new WaitForSeconds(MoveLeadTime);

            _hitTarget.Protect(_spawnProtection);
            _stamina.RestoreFull();
            _inventory.GiveStartingItems();
            _hotbar.ResetSelection();
            _health.RestoreFull();
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void TeleportRpc(Vector3 position, Quaternion rotation)
        {
            _controller.Teleport(position, rotation);
        }
    }
}
