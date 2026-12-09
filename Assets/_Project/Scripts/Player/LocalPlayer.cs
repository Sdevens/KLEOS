using System;
using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.SurvivalStats;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Player
{
    /// <summary>
    /// Announces when the player controlled by this computer appears, so the camera and
    /// on-screen bars can attach to that player and ignore everyone else's.
    /// </summary>
    [RequireComponent(typeof(PlayerIdentity))]
    public class LocalPlayer : NetworkBehaviour
    {
        [Tooltip("The point the camera follows.")]
        [SerializeField] private Transform _cameraTarget;
        [SerializeField] private Stamina _stamina;
        [SerializeField] private Health _health;
        [SerializeField] private PlayerCombat _combat;
        [SerializeField] private PlayerHitTarget _hitTarget;
        [SerializeField] private PlayerHotbar _hotbar;
        [SerializeField] private Quiver _quiver;
        [SerializeField] private PlayerBow _bow;
        [SerializeField] private AimSway _sway;
        [SerializeField] private PlayerLook _look;
        [SerializeField] private PlayerInventory _inventory;
        [SerializeField] private PlayerInteractor _interactor;
        [SerializeField] private PlayerConsumables _consumables;

        public static event Action<LocalPlayer> Spawned;
        public static event Action Despawned;

        public Transform CameraTarget => _cameraTarget;
        public Stamina Stamina => _stamina;
        public Health Health => _health;
        public PlayerCombat Combat => _combat;
        public PlayerHitTarget HitTarget => _hitTarget;
        public PlayerHotbar Hotbar => _hotbar;
        public Quiver Quiver => _quiver;
        public PlayerBow Bow => _bow;
        public AimSway Sway => _sway;
        public PlayerLook Look => _look;
        public PlayerInventory Inventory => _inventory;
        public PlayerInteractor Interactor => _interactor;
        public PlayerConsumables Consumables => _consumables;

        // Runs after every script on the player has finished its own spawn setup.
        protected override void OnNetworkPostSpawn()
        {
            if (GetComponent<PlayerIdentity>().IsLocalHuman)
            {
                Spawned?.Invoke(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            if (GetComponent<PlayerIdentity>().IsLocalHuman)
            {
                Despawned?.Invoke();
            }
        }
    }
}
