using System;
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Combat;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.Trials
{
    /// <summary>
    /// One tunnel through a wall. Local +z points into the wall (toward the middle), local z = 0 is the
    /// mouth. The corridor goes straight in, turns left or right, then reaches a wide hall and the far exit.
    /// In Loop mode a plug blocks the far side of the corner, and anyone reaching the corner is put back
    /// in the corridor, facing out, behind a quick dip to black. The host sets the mode and the turn; the
    /// rest follows on every computer.
    /// </summary>
    public class Tunnel : NetworkBehaviour
    {
        /// <summary>Everything that exists for one of the two turns.</summary>
        [Serializable]
        private class Variant
        {
            [SerializeField] private GameObject _root;
            [SerializeField] private GameObject _plug;
            [SerializeField] private GameObject _innerDoor;

            public GameObject Root => _root;
            public GameObject Plug => _plug;
            public GameObject InnerDoor => _innerDoor;
        }

        private static readonly List<Tunnel> ActiveTunnels = new List<Tunnel>();

        [SerializeField] private TunnelGroup _group;
        [SerializeField] private Variant _left;
        [SerializeField] private Variant _right;
        [Tooltip("Walls the mouth up.")]
        [SerializeField] private GameObject _outerDoor;
        [Header("Shape (set by the tunnel builder)")]
        [Tooltip("Length of the straight corridor from the mouth to the corner, in meters.")]
        [SerializeField, Min(5f)] private float _corridorLength = 56f;
        [Tooltip("How wide the hall is along the tunnel (z), in meters.")]
        [SerializeField, Min(2f)] private float _hallWidth = 12f;
        [Tooltip("How far the hall runs sideways from the corridor, in meters.")]
        [SerializeField, Min(5f)] private float _hallLength = 34f;
        [Tooltip("Total length from the mouth to the far exit, in meters.")]
        [SerializeField, Min(20f)] private float _depth = 100f;
        [Tooltip("Where the corner trigger sits across the corridor (x, toward the turn).")]
        [SerializeField, Min(0.5f)] private float _loopX = 2.8f;
        [Tooltip("The black dip when a person is sent back out, in seconds.")]
        [SerializeField, Min(0.05f)] private float _fadeSeconds = 0.2f;
        [Tooltip("Where someone is put when sent back: this far in along the corridor, facing out.")]
        [SerializeField, Min(1f)] private float _returnDepth = 8f;

        private Vector2 LoopSpot => new Vector2(_loopX, _corridorLength + _hallWidth * 0.5f);
        private Vector2 LoopHalfSize => new Vector2(1f, _hallWidth * 0.5f);

        private readonly NetworkVariable<bool> _turnRight = new NetworkVariable<bool>();
        private readonly NetworkVariable<byte> _mode = new NetworkVariable<byte>();

        public static IReadOnlyList<Tunnel> All => ActiveTunnels;

        public TunnelGroup Group => _group;

        public TunnelMode Mode => (TunnelMode)_mode.Value;

        public bool TurnRight => _turnRight.Value;

        /// <summary>A point just outside the mouth.</summary>
        public Vector3 MouthPoint => transform.TransformPoint(0f, 0f, -2f);

        /// <summary>Number of way points inside the tunnel, from the mouth to the far side.</summary>
        public int RouteCount => 5;

        /// <summary>The way point index of the middle of the hall.</summary>
        public int HallIndex => 3;

        public int ExitIndex => 4;

        /// <summary>A point just beyond the far exit.</summary>
        public Vector3 ExitOutside => RoutePoint(ExitIndex);

        /// <summary>The way a person stands when put out of the far exit (facing away from the mouth).</summary>
        public Quaternion ExitFacing => transform.rotation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveTunnels.Clear();
        }

        /// <summary>The nearest tunnel of a group, or null.</summary>
        public static Tunnel Nearest(TunnelGroup group, Vector3 point)
        {
            Tunnel best = null;
            float bestDistance = float.MaxValue;
            foreach (Tunnel tunnel in ActiveTunnels)
            {
                float distance = (tunnel.MouthPoint - point).sqrMagnitude;
                if (tunnel._group == group && distance < bestDistance)
                {
                    best = tunnel;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>The way points a walker follows through the tunnel, in world space.</summary>
        public Vector3 RoutePoint(int index)
        {
            float side = _turnRight.Value ? 1f : -1f;
            switch (index)
            {
                case 0: return transform.TransformPoint(0f, 0f, 1.5f);
                case 1: return transform.TransformPoint(0f, 0f, LoopSpot.y);
                case 2: return transform.TransformPoint(side * LoopSpot.x, 0f, LoopSpot.y);
                case 3: return transform.TransformPoint(side * (_hallLength - 1.75f), 0f, LoopSpot.y);
                default: return transform.TransformPoint(side * (_hallLength - 1.75f), 0f, _depth + 1.5f);
            }
        }

        /// <summary>True for a point past the mouth and before the far exit.</summary>
        public bool IsInside(Vector3 point)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            return local.z >= 1f && local.z <= _depth + 0.2f && Mathf.Abs(local.x) <= _hallLength + 2f &&
                Mathf.Abs(local.y) < 12f;
        }

        /// <summary>Host only.</summary>
        public void ServerSet(bool turnRight, TunnelMode mode)
        {
            if (IsSpawned && IsServer)
            {
                _turnRight.Value = turnRight;
                _mode.Value = (byte)mode;
            }
        }

        /// <summary>Host only.</summary>
        public void ServerSetMode(TunnelMode mode)
        {
            if (IsSpawned && IsServer)
            {
                _mode.Value = (byte)mode;
            }
        }

        private void OnEnable()
        {
            ActiveTunnels.Add(this);
        }

        private void OnDisable()
        {
            ActiveTunnels.Remove(this);
        }

        public override void OnNetworkSpawn()
        {
            _turnRight.OnValueChanged += HandleTurnChanged;
            _mode.OnValueChanged += HandleModeChanged;
            Apply();
        }

        public override void OnNetworkDespawn()
        {
            _turnRight.OnValueChanged -= HandleTurnChanged;
            _mode.OnValueChanged -= HandleModeChanged;
        }

        private void HandleTurnChanged(bool previous, bool current)
        {
            Apply();
        }

        private void HandleModeChanged(byte previous, byte current)
        {
            Apply();
        }

        private void Apply()
        {
            bool right = _turnRight.Value;
            TunnelMode mode = Mode;
            ApplyVariant(_right, right, mode);
            ApplyVariant(_left, !right, mode);
            _outerDoor.SetActive(mode == TunnelMode.Locked || mode == TunnelMode.Through);
        }

        private static void ApplyVariant(Variant variant, bool isShown, TunnelMode mode)
        {
            variant.Root.SetActive(isShown);
            variant.Plug.SetActive(mode == TunnelMode.Loop);
            variant.InnerDoor.SetActive(mode != TunnelMode.Through);
        }

        private void Update()
        {
            if (!IsSpawned || Mode != TunnelMode.Loop)
            {
                return;
            }

            SendPlayersBack();
            if (IsServer)
            {
                SendMobsBack();
            }
        }

        private bool IsAtCorner(Vector3 point)
        {
            float side = _turnRight.Value ? 1f : -1f;
            Vector3 local = transform.InverseTransformPoint(point);
            return Mathf.Abs(local.x - side * LoopSpot.x) <= LoopHalfSize.x &&
                Mathf.Abs(local.z - LoopSpot.y) <= LoopHalfSize.y && Mathf.Abs(local.y) < 6f;
        }

        // Each computer moves the characters it owns: people on their own screen, bots on the host's.
        private void SendPlayersBack()
        {
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (!player.IsOwner || player.Parts.Health.IsDead || !IsAtCorner(player.transform.position))
                {
                    continue;
                }

                Vector3 outside = transform.TransformPoint(0f, 0.05f, _returnDepth);
                Quaternion facing = Quaternion.LookRotation(-transform.forward, Vector3.up);
                player.GetComponent<PlayerController>().Teleport(outside, facing);
                player.GetComponent<PlayerLook>().SetAim(facing.eulerAngles.y, 0f);
                if (player.IsLocalHuman)
                {
                    ScreenFade.Cut(_fadeSeconds);
                }
            }
        }

        private void SendMobsBack()
        {
            foreach (HitTarget target in HitTarget.All)
            {
                if (!(target is MobHitTarget mob) || !IsAtCorner(mob.transform.position))
                {
                    continue;
                }

                NavMeshAgent agent = mob.GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled)
                {
                    Quaternion facing = Quaternion.LookRotation(-transform.forward, Vector3.up);
                    agent.Warp(transform.TransformPoint(0f, 0.05f, -2.5f));
                    mob.transform.rotation = facing;
                }
            }
        }
    }
}
