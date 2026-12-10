using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Throws a dagger (middle mouse). The swing is a normal combat action, so stamina, timing and
    /// the arm motion are the usual ones; when the windup ends the host takes the dagger out of the
    /// loadout and flies it. It hurts whoever it hits and then lands in the world as a pickup that
    /// has to be collected again. Every screen sees the same flight, but only the host decides
    /// hits. Aim is level with the way the character faces, with a little lift.
    /// </summary>
    [RequireComponent(typeof(PlayerCombat))]
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerHotbar))]
    [RequireComponent(typeof(PlayerIdentity))]
    public class DaggerThrow : NetworkBehaviour
    {
        private struct Flight
        {
            public int Id;
            public Vector3 Position;
            public Vector3 Velocity;
            public float Age;
            public ItemDefinition Item;
            public MeleeWeapon Weapon;
        }

        private class Visual
        {
            public Transform Root;
            public Vector3 Position;
            public Vector3 Velocity;
            public float Gravity;
            public float TimeLeft;
        }

        [Tooltip("Where the dagger leaves the hand, relative to the feet: x right, y up, z forward.")]
        [SerializeField] private Vector3 _releasePoint = new Vector3(0.35f, 1.35f, 0.6f);
        [Tooltip("The throw is aimed this many degrees upward, to make up for dropping on the way.")]
        [SerializeField, Range(0f, 15f)] private float _lift = 3f;
        [Tooltip("How fat the flying dagger is for hit checks, in meters.")]
        [SerializeField, Min(0f)] private float _hitRadius = 0.15f;
        [Tooltip("What stops a dagger, such as walls and the ground.")]
        [SerializeField] private LayerMask _wallMask = 1;
        [Tooltip("How hard a hit pushes the target, in meters per second.")]
        [SerializeField, Min(0f)] private float _knockback = 2f;

        private readonly List<Flight> _flights = new List<Flight>();
        private readonly Dictionary<int, Visual> _visuals = new Dictionary<int, Visual>();

        private PlayerCombat _combat;
        private PlayerInventory _inventory;
        private PlayerHotbar _hotbar;
        private PlayerIdentity _identity;
        private int _nextId;

        /// <summary>This player is holding a dagger that could be thrown (checked on the owner's computer and the host's).</summary>
        public bool HasThrowable => FindThrowSlot() >= 0;

        private void Awake()
        {
            _combat = GetComponent<PlayerCombat>();
            _inventory = GetComponent<PlayerInventory>();
            _hotbar = GetComponent<PlayerHotbar>();
            _identity = GetComponent<PlayerIdentity>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _combat.ThrowReleased += Release;
            }
        }

        public override void OnNetworkDespawn()
        {
            _combat.ThrowReleased -= Release;
            _flights.Clear();
            foreach (Visual visual in _visuals.Values)
            {
                if (visual.Root != null)
                {
                    Destroy(visual.Root.gameObject);
                }
            }

            _visuals.Clear();
        }

        // The slot of the dagger that would be thrown: the off hand's first when dual wielding.
        private int FindThrowSlot()
        {
            if (!IsSpawned || !(IsOwner || IsServer))
            {
                return -1;
            }

            int[] order = _hotbar.IsDualWielding
                ? new[] { _hotbar.OffSlot, _hotbar.MainSlot }
                : new[] { _hotbar.SelectedSlot };
            foreach (int slot in order)
            {
                ItemDefinition item = _inventory.GetItem(slot);
                if (item != null && item.Type == ItemType.Weapon && item.WeaponType == WeaponType.Dagger)
                {
                    return slot;
                }
            }

            return -1;
        }

        // Host only: the windup of the throw is over, so the dagger leaves the hand.
        private void Release()
        {
            int slot = FindThrowSlot();
            MeleeWeapon weapon = _combat.Weapon;
            ItemDefinition item = slot >= 0 ? _inventory.TakeWeaponFromSlot(slot) : null;
            if (item == null)
            {
                return;
            }

            // If the thrown dagger was the only thing in hand, pick something else up.
            if (_inventory.GetSlot(_hotbar.SelectedSlot).IsEmpty)
            {
                int other = _hotbar.SelectedSlot == LoadoutSlots.MeleeA ? LoadoutSlots.MeleeB : LoadoutSlots.MeleeA;
                _hotbar.SelectOnServer(_inventory.GetSlot(other).IsEmpty ? _inventory.AxeSlot : other);
            }

            Quaternion facing = transform.rotation;
            Vector3 direction = facing * Quaternion.Euler(-_lift, 0f, 0f) * Vector3.forward;
            Flight flight = new Flight
            {
                Id = ++_nextId,
                Position = transform.position + facing * _releasePoint,
                Velocity = direction * weapon.ThrowSpeed,
                Item = item,
                Weapon = weapon,
            };

            _flights.Add(flight);
            LaunchRpc(flight.Id, flight.Position, flight.Velocity, _inventory.Database.GetId(item),
                weapon.ThrowGravity, weapon.ThrowLifetime);
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            MoveVisuals();
            if (IsServer)
            {
                MoveFlights();
            }
        }

        // ---------- Host: the real flight ----------

        private void MoveFlights()
        {
            float dt = Time.deltaTime;
            for (int i = _flights.Count - 1; i >= 0; i--)
            {
                Flight flight = _flights[i];
                Vector3 next = flight.Position + flight.Velocity * dt;
                flight.Velocity.y -= flight.Weapon.ThrowGravity * dt;
                flight.Age += dt;

                if (Physics.Linecast(flight.Position, next, out RaycastHit wall, _wallMask,
                        QueryTriggerInteraction.Ignore))
                {
                    Land(flight, wall.point - flight.Velocity.normalized * 0.05f);
                    _flights.RemoveAt(i);
                    continue;
                }

                if (TryHitTarget(flight, flight.Position, next))
                {
                    Land(flight, next);
                    _flights.RemoveAt(i);
                    continue;
                }

                if (flight.Age >= flight.Weapon.ThrowLifetime)
                {
                    Land(flight, next);
                    _flights.RemoveAt(i);
                    continue;
                }

                flight.Position = next;
                _flights[i] = flight;
            }
        }

        private bool TryHitTarget(Flight flight, Vector3 from, Vector3 to)
        {
            foreach (HitTarget target in HitTarget.All)
            {
                if (target.gameObject == gameObject || (target.Health != null && target.Health.IsDead))
                {
                    continue;
                }

                if (target.TryGetComponent(out PlayerIdentity other) && !_identity.IsEnemyOf(other))
                {
                    continue;
                }

                Vector3 feet = target.LatestPosition;
                Vector3 bottom = feet + Vector3.up * target.Radius;
                Vector3 top = feet + Vector3.up * (target.Height - target.Radius);
                float reach = target.Radius + _hitRadius;
                if (SegmentMath.SqrDistance(from, to, bottom, top) > reach * reach)
                {
                    continue;
                }

                Vector3 direction = flight.Velocity;
                direction.y = 0f;
                direction = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;

                HitInfo hit = new HitInfo(flight.Weapon.ThrowDamage, direction, _knockback, false, 0f,
                    flight.Weapon.ThrowReaction, false, 0f, true);
                HitOutcome outcome = target.ReceiveHit(hit, out float damageDealt);
                if (outcome == HitOutcome.Ignored)
                {
                    // A dodging target lets it fly past.
                    continue;
                }

                SurvivalGame.Economy.CreditRewards.RecordHit(target, GetComponent<SurvivalGame.Player.PlayerIdentity>());
                SurvivalGame.Stats.MatchStats.RecordDamage(GetComponent<SurvivalGame.Player.PlayerIdentity>(), target,
                    damageDealt, "Thrown dagger");
                ShowImpactRpc(target, outcome, damageDealt, direction);
                return true;
            }

            return false;
        }

        // The dagger drops to the ground as an item, to be picked up again.
        private void Land(Flight flight, Vector3 position)
        {
            ItemPickup.Spawn(_inventory.PickupPrefab, new ItemStack(_inventory.Database.GetId(flight.Item), 1),
                position, position, _inventory);
            StopRpc(flight.Id, position);
        }

        // ---------- Everyone: the picture of the flight ----------

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void LaunchRpc(int id, Vector3 position, Vector3 velocity, ushort itemId, float gravity, float lifetime)
        {
            ItemDefinition item = _inventory.Database.Get(itemId);
            Transform root = WeaponModelBuilder.BuildItem(item, null);
            if (root == null)
            {
                return;
            }

            root.SetPositionAndRotation(position, Quaternion.LookRotation(velocity));
            _visuals[id] = new Visual
            {
                Root = root,
                Position = position,
                Velocity = velocity,
                Gravity = gravity,
                TimeLeft = lifetime + 0.5f,
            };
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void StopRpc(int id, Vector3 position)
        {
            if (_visuals.Remove(id, out Visual visual) && visual.Root != null)
            {
                Destroy(visual.Root.gameObject);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ShowImpactRpc(NetworkBehaviourReference targetReference, HitOutcome outcome, float damage,
            Vector3 direction)
        {
            if (targetReference.TryGet(out HitTarget target))
            {
                target.ShowHit(outcome, damage, direction);
            }
        }

        private readonly List<int> _expired = new List<int>();

        private void MoveVisuals()
        {
            if (_visuals.Count == 0)
            {
                return;
            }

            float dt = Time.deltaTime;
            _expired.Clear();
            foreach (KeyValuePair<int, Visual> pair in _visuals)
            {
                Visual visual = pair.Value;
                visual.Position += visual.Velocity * dt;
                visual.Velocity.y -= visual.Gravity * dt;
                visual.TimeLeft -= dt;
                if (visual.Root != null && visual.Velocity.sqrMagnitude > 0.01f)
                {
                    visual.Root.SetPositionAndRotation(visual.Position, Quaternion.LookRotation(visual.Velocity));
                }

                if (visual.TimeLeft <= 0f)
                {
                    _expired.Add(pair.Key);
                }
            }

            // A picture whose landing message was lost doesn't fly for ever.
            foreach (int id in _expired)
            {
                if (_visuals.Remove(id, out Visual visual) && visual.Root != null)
                {
                    Destroy(visual.Root.gameObject);
                }
            }
        }
    }
}
