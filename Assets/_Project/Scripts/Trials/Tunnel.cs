using System;
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.CameraRig;
using SurvivalGame.Combat;
using SurvivalGame.Economy;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.Trials
{
    /// <summary>
    /// One doorway through a wall, from outside a plain door in a wall of normal thickness. Inside the wall is a
    /// short S-shaped nook (see <see cref="TunnelLayout"/>); the long labyrinth lives in a hidden space far below
    /// the map and is reached by an invisible swap at the middle of the nook.
    /// Local +z runs from the outer doorway (z = 0) to the inner doorway (z = wall thickness).
    ///
    /// Modes: Loop (early entry: the swap turns you half a turn around the nook's middle, so you walk back out),
    /// Open (the swap takes you to the hidden corridor, far exit shut), Locked (doorway walled up, far exit shut),
    /// Through (doorway walled up, far exit open). The host sets the mode and the side the nook bends to; the rest
    /// follows on every computer. Each computer moves the characters it owns; the host moves mobs.
    /// </summary>
    public class Tunnel : NetworkBehaviour, IInteractable
    {
        /// <summary>Everything that exists for one of the two bends.</summary>
        [Serializable]
        private class Variant
        {
            [SerializeField] private GameObject _root;
            [SerializeField] private Transform _hidden;
            [SerializeField] private GameObject _innerDoor;
            [SerializeField] private Transform _stall;

            public Transform Stall => _stall;
            public GameObject Root => _root;
            public Transform Hidden => _hidden;
            public GameObject InnerDoor => _innerDoor;
        }

        private static readonly List<Tunnel> ActiveTunnels = new List<Tunnel>();

        [SerializeField] private TunnelGroup _group;
        [SerializeField] private Variant _left;
        [SerializeField] private Variant _right;
        [Tooltip("Walls the doorway up.")]
        [SerializeField] private GameObject _outerDoor;
        [Header("Shape (set by the tunnel builder)")]
        [Tooltip("Thickness of the wall this gate fills, in meters (even).")]
        [SerializeField, Min(24f)] private float _thickness = 24f;
        [Tooltip("The TunnelLayout.Version this prefab was built with; the editor rebuilds older ones on its own.")]
        [SerializeField] private int _layoutVersion;
        [Tooltip("How far below the gate the hidden corridor lies, in meters. Each gate has its own level.")]
        [SerializeField, Min(50f)] private float _hiddenDepth = 250f;

        private readonly NetworkVariable<bool> _turnRight = new NetworkVariable<bool>();
        private readonly NetworkVariable<byte> _mode = new NetworkVariable<byte>();
        private readonly NetworkVariable<int> _stockSeed = new NetworkVariable<int>();
        private System.Collections.Generic.List<ShopCatalog.Offer> _offers;
        private int _offersSeed = -1;
        private readonly Dictionary<int, Vector3> _lastLocal = new Dictionary<int, Vector3>();

        public static IReadOnlyList<Tunnel> All => ActiveTunnels;

        public TunnelGroup Group => _group;

        public TunnelMode Mode => (TunnelMode)_mode.Value;

        public bool TurnRight => _turnRight.Value;

        private float Side => _turnRight.Value ? 1f : -1f;

        /// <summary>
        /// False for a city-wall doorway in a map section that is closed this round (nobody can walk to it).
        /// Always true for the colosseum tunnels.
        /// </summary>
        public bool IsReachable => _group != TunnelGroup.CityWall || SurvivalGame.World.MapSections.IsGateOpen(MouthPoint);

        /// <summary>A point just outside the doorway.</summary>
        public Vector3 MouthPoint => transform.TransformPoint(0f, 0f, -2f);

        /// <summary>Number of way points from the doorway to the far side.</summary>
        public int RouteCount => 10;

        /// <summary>The way point where walkers wait for the far exit to open (the hall).</summary>
        public int HallIndex => 4;

        /// <summary>The last way point, just beyond the far exit.</summary>
        public int ExitIndex => 9;

        /// <summary>The middle of the hall's entrance, in the hidden corridor (the merchant stands just past it).</summary>
        public Vector3 HallPoint => RoutePoint(HallIndex);

        /// <summary>A point just beyond the far exit.</summary>
        public int LayoutVersion => _layoutVersion;

        public Vector3 ExitOutside => transform.TransformPoint(0f, 0f, _thickness + 2.5f);

        /// <summary>The way a person stands when put out of the far exit (facing away from the entrance).</summary>
        public Quaternion ExitFacing => transform.rotation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveTunnels.Clear();
        }

        /// <summary>The nearest tunnel of a group, or null.</summary>
        public static Tunnel Nearest(TunnelGroup group, Vector3 point)
        {
            // Doorways walled off from the open map sections only count if nothing else is left.
            Tunnel best = null;
            Tunnel bestAny = null;
            float bestDistance = float.MaxValue;
            float bestAnyDistance = float.MaxValue;
            foreach (Tunnel tunnel in ActiveTunnels)
            {
                if (tunnel._group != group)
                {
                    continue;
                }

                float distance = (tunnel.MouthPoint - point).sqrMagnitude;
                if (distance < bestAnyDistance)
                {
                    bestAny = tunnel;
                    bestAnyDistance = distance;
                }

                if (distance < bestDistance && tunnel.IsReachable)
                {
                    best = tunnel;
                    bestDistance = distance;
                }
            }

            return best != null ? best : bestAny;
        }

        // A point in the gate frame as a world point; hidden points sit far below.
        private Vector3 WorldPoint(float x, float z, bool hidden)
        {
            return transform.TransformPoint(x, hidden ? -_hiddenDepth : 0f, z);
        }

        /// <summary>
        /// The way points a walker follows, in world space. The ones after the swap lie in the hidden corridor
        /// (flat, they sit right under the real ones), so a walker simply heads for the next one in a straight line.
        /// </summary>
        public Vector3 RoutePoint(int index)
        {
            float s = Side;
            Vector2 passageMiddle = TunnelLayout.ExitCopyMiddle(s, _thickness);
            switch (index)
            {
                case 0: return WorldPoint(0f, 1.5f, false);
                case 1: return WorldPoint(0f, TunnelLayout.Leg, false);
                case 2: return WorldPoint(TunnelLayout.Span * 0.5f * s + 1.5f * s, TunnelLayout.Leg, false);
                case 3: return WorldPoint(TunnelLayout.Span * s, TunnelLayout.Leg, true);
                case 4: return WorldPoint(TunnelLayout.Span * s, TunnelLayout.HallZ, true);
                case 5: return WorldPoint(TunnelLayout.PassageX * s, TunnelLayout.HallZ, true);
                case 6: return WorldPoint(TunnelLayout.PassageX * s, passageMiddle.y, true);
                case 7: return WorldPoint(passageMiddle.x + 1.5f * s, passageMiddle.y, true);
                case 8: return WorldPoint(0f, _thickness - TunnelLayout.Leg, false);
                default: return ExitOutside;
            }
        }

        /// <summary>Which space a way point is in: 1 the entrance nook, 2 the hidden corridor, 3 the exit nook.</summary>
        public int RouteSpace(int index)
        {
            return index <= 2 ? 1 : index <= 7 ? 2 : 3;
        }

        /// <summary>Which space a point is in: 0 outside, 1 entrance nook, 2 hidden corridor, 3 exit nook.</summary>
        public int SpaceOf(Vector3 point)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            if (local.y < -_hiddenDepth * 0.5f)
            {
                bool hidden = local.y > -_hiddenDepth - 6f && local.y < -_hiddenDepth + 14f &&
                    Mathf.Abs(local.x) <= 40f && local.z >= -4f && local.z <= TunnelLayout.HiddenMaxZ;
                return hidden ? 2 : 0;
            }

            bool inBlock = local.z >= 1f && local.z <= _thickness + 0.2f && Mathf.Abs(local.x) <= TunnelLayout.BlockHalfWidth &&
                local.y > -3f && local.y < 12f;
            if (!inBlock)
            {
                return 0;
            }

            float across = local.x * Side;
            if (across > 2.5f)
            {
                return 1;
            }

            if (across < -2.5f)
            {
                return 3;
            }

            return local.z < _thickness * 0.5f ? 1 : 3;
        }

        /// <summary>True for a point past the doorway and before the far exit, in the nooks or the hidden corridor.</summary>
        public bool IsInside(Vector3 point)
        {
            return SpaceOf(point) != 0;
        }

        /// <summary>Host only.</summary>
        public void ServerSet(bool turnRight, TunnelMode mode)
        {
            if (IsSpawned && IsServer)
            {
                _turnRight.Value = turnRight;
                _mode.Value = (byte)mode;
                _stockSeed.Value = UnityEngine.Random.Range(1, 1000000);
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
            PlayerInteractor.Register(this);
        }

        private void OnDisable()
        {
            ActiveTunnels.Remove(this);
            PlayerInteractor.Unregister(this);
        }

        // ---------- The merchant ----------

        /// <summary>Black market 1 is in the city wall tunnels, black market 2 in the colosseum ones.</summary>
        public int MarketNumber => _group == TunnelGroup.Colosseum ? 2 : 1;

        /// <summary>The merchant is in the hall whenever the labyrinth can be entered (not while it loops).</summary>
        public bool MerchantOpen => IsSpawned && Mode != TunnelMode.Loop;

        /// <summary>Where the merchant stands (the active bend's stall).</summary>
        public Transform StallTransform
        {
            get
            {
                Transform stall = (_turnRight.Value ? _right : _left).Stall;
                return stall != null ? stall : transform;
            }
        }

        /// <summary>What this merchant sells, the same on every computer.</summary>
        public System.Collections.Generic.List<ShopCatalog.Offer> GetOffers(ItemDatabase database)
        {
            int seed = _stockSeed.Value * 31 + (_turnRight.Value ? 1 : 0);
            if (_offers == null || _offersSeed != seed)
            {
                _offers = ShopCatalog.BuildOffers(database, MarketNumber, _stockSeed.Value);
                _offersSeed = seed;
            }

            return _offers;
        }

        Transform IInteractable.Transform => StallTransform;

        public bool CanInteract => MerchantOpen;

        public bool IsAvailableTo(PlayerInventory player)
        {
            return MerchantOpen && SpaceOf(player.Position) == 2;
        }

        public string GetPrompt(PlayerInventory player)
        {
            return "Trade with the merchant";
        }

        public string GetDetails(PlayerInventory player)
        {
            return MarketNumber == 1 ? "Black market" : "Black market, better stock";
        }

        public void SetHighlighted(bool isHighlighted)
        {
        }

        public void Interact(PlayerInventory player)
        {
            if (IsServer && IsAvailableTo(player))
            {
                OpenShopRpc(player.NetworkObjectId);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void OpenShopRpc(ulong playerObjectId)
        {
            PlayerCredits local = PlayerCredits.Local;
            if (local != null && local.NetworkObjectId == playerObjectId)
            {
                MerchantUi.Open(this);
            }
        }

        private void Awake()
        {
            // The BLACK MARKET signs are hidden behind walls (Unity's own text shader draws through them).
            foreach (TextMesh sign in GetComponentsInChildren<TextMesh>(true))
            {
                SurvivalGame.UI.WorldLabel.Attach(sign.gameObject, sign.transform.parent);
            }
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

        private void ApplyVariant(Variant variant, bool isShown, TunnelMode mode)
        {
            variant.Root.SetActive(isShown);
            variant.Hidden.localPosition = new Vector3(0f, -_hiddenDepth, 0f);
            variant.InnerDoor.SetActive(mode != TunnelMode.Through);
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            SwapPlayers();
            if (IsServer && Mode == TunnelMode.Loop)
            {
                SendMobsOut();
            }
        }

        // ---------- The swaps ----------

        private void SwapPlayers()
        {
            float side = Side;
            Vector2 entrance = TunnelLayout.EntranceMiddle(side);
            Vector2 exitCopy = TunnelLayout.ExitCopyMiddle(side, _thickness);
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (!player.IsOwner || player.Parts.Health.IsDead)
                {
                    continue;
                }

                int id = (int)player.NetworkObjectId;
                Vector3 local = transform.InverseTransformPoint(player.transform.position);
                bool near = Mathf.Abs(local.x) < 30f && local.z > -3f && local.z < TunnelLayout.HiddenMaxZ + 3f;
                if (!near)
                {
                    _lastLocal.Remove(id);
                    continue;
                }

                if (_lastLocal.TryGetValue(id, out Vector3 previous))
                {
                    Vector3 swapped = local;
                    if (!TrySwap(player, previous, local, side, entrance, exitCopy, out swapped))
                    {
                        swapped = local;
                    }

                    local = swapped;
                }

                _lastLocal[id] = local;
            }
        }

        // Crossing the middle plane of a nook's long leg (and walking, not being carried far) triggers a swap.
        private bool TrySwap(PlayerIdentity player, Vector3 previous, Vector3 current, float side, Vector2 entrance,
            Vector2 exitCopy, out Vector3 landing)
        {
            landing = current;
            float dx = current.x - previous.x;
            if (Mathf.Abs(dx) > 3f || Mathf.Abs(current.z - previous.z) > 3f || Mathf.Abs(current.y - previous.y) > 3f)
            {
                return false;
            }

            bool hidden = current.y < -_hiddenDepth * 0.5f;
            float away = Mathf.Sign(dx) * side;

            if (!hidden)
            {
                bool crossed = (previous.x - entrance.x) * (current.x - entrance.x) < 0f &&
                    Mathf.Abs(current.z - entrance.y) <= 2.2f && current.y > -3f && current.y < 8f;
                if (!crossed)
                {
                    return false;
                }

                if (Mode == TunnelMode.Loop || away < 0f)
                {
                    // Half a turn about the middle: the nook looks the same both ways round, so you just walk out.
                    landing = new Vector3(2f * entrance.x - current.x, current.y, 2f * entrance.y - current.z);
                    Move(player, landing, true);
                }
                else
                {
                    landing = current + new Vector3(0f, -_hiddenDepth, 0f);
                    Move(player, landing, false);
                }

                return true;
            }

            if (Mode == TunnelMode.Through && away > 0f)
            {
                bool crossed = (previous.x - exitCopy.x) * (current.x - exitCopy.x) < 0f &&
                    Mathf.Abs(current.z - exitCopy.y) <= 2.2f && current.y < -_hiddenDepth + 8f;
                if (crossed)
                {
                    Vector2 shift = TunnelLayout.ExitCopyShift(side, _thickness);
                    landing = current + new Vector3(-shift.x, _hiddenDepth, -shift.y);
                    Move(player, landing, false);
                    return true;
                }
            }

            return false;
        }

        private void Move(PlayerIdentity player, Vector3 localTarget, bool halfTurn)
        {
            Vector3 position = transform.TransformPoint(localTarget);
            Quaternion rotation = player.transform.rotation;
            if (halfTurn)
            {
                rotation = Quaternion.AngleAxis(180f, Vector3.up) * rotation;
            }

            player.GetComponent<PlayerController>().Teleport(position, rotation, true);
            if (player.IsLocalHuman)
            {
                LocalPlayerCamera.Snap();
            }
        }

        // Mobs have no business in the nooks: put any that wander in back outside.
        private void SendMobsOut()
        {
            foreach (HitTarget target in HitTarget.All)
            {
                if (!(target is MobHitTarget mob))
                {
                    continue;
                }

                int space = SpaceOf(mob.transform.position);
                if (space != 1 && space != 3)
                {
                    continue;
                }

                NavMeshAgent agent = mob.GetComponent<NavMeshAgent>();
                if (agent != null && agent.enabled)
                {
                    float z = space == 1 ? -2.5f : _thickness + 2.5f;
                    agent.Warp(transform.TransformPoint(0f, 0.05f, z));
                }
            }
        }
    }
}
