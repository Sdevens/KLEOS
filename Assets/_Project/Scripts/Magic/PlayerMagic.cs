using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Combat;
using SurvivalGame.Economy;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// A player's spells. Up to three sigils are equipped, one per slot; R picks the slot and F casts it (hold for a
    /// beam). The owner's computer reads the keys and aims, the host does everything else: ichor, cooldowns, damage,
    /// vines, bolts. Everyone sees the results through effect RPCs (<see cref="MagicVisuals"/>). Bots press the same
    /// buttons and only supply an aim point.
    ///
    /// Favor (1 to 5) raises spell damage, the ichor pool and its refill. Spells are HitInfo hits marked as magic:
    /// they can be dodged and blocked by cover, a weapon block only takes part of them away and nothing parries them.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    public class PlayerMagic : NetworkBehaviour, IHitModifier
    {
        public const int SlotCount = 3;

        [Header("Casting")]
        [Tooltip("How often a held beam does damage, in seconds.")]
        [SerializeField, Min(0.02f)] private float _beamTick = 0.1f;
        [Tooltip("Walking speed share while channeling a beam.")]
        [SerializeField, Range(0.1f, 1f)] private float _beamWalkShare = 0.45f;
        [Tooltip("Seconds of beam time at which damage and the stun are at full.")]
        [SerializeField, Min(0.5f)] private float _fullCharge = 2.5f;
        [SerializeField, Min(0f)] private float _refillDelay = 1f;
        [SerializeField] private LayerMask _wallMask = ~0;

        [Header("Vines and the Unique")]
        [SerializeField, Min(1f)] private float _vineRadius = 2.2f;
        [SerializeField, Min(0.5f)] private float _rootSeconds = 3.5f;
        [SerializeField, Min(1f)] private float _vineLifetime = 8f;
        [SerializeField, Min(0f)] private float _burnDamage = 25f;
        [Tooltip("How often the holder of the Unique sigil is shown to everyone, and for how long.")]
        [SerializeField, Min(5f)] private float _revealEvery = 25f;
        [SerializeField, Min(1f)] private float _revealSeconds = 4f;

        private sealed class VineZone
        {
            public int Id;
            public Vector3 Position;
            public float Until;
            public readonly List<HitTarget> Held = new List<HitTarget>();
        }

        private sealed class Bolt
        {
            public int Id;
            public Vector3 Position;
            public Vector3 Velocity;
            public float Until;
            public float Damage;
            public God God;
        }

        private static readonly List<VineZone> Vines = new List<VineZone>();
        // Host only: who Poseidon's wave has soaked, and until when (players and mobs alike).
        private static readonly Dictionary<HitTarget, float> SoakedUntil = new Dictionary<HitTarget, float>();
        private sealed class Puddle
        {
            public Vector3 Position;
            public float Radius;
            public float Until;
            public float NextZap;
        }

        // Host only: the puddles Poseidon's wave leaves behind (shared by every player).
        private static readonly List<Puddle> Puddles = new List<Puddle>();
        private static int _puddlesFrame = -1;
        private static int _vineIds;
        private static int _vinesFrame = -1;

        private NetworkList<ushort> _slots;
        private readonly NetworkVariable<float> _ichor = new NetworkVariable<float>();
        private readonly NetworkVariable<byte> _favor = new NetworkVariable<byte>(1);
        // The chosen spell, written by the owner so every computer can show it over the character's head.
        private readonly NetworkVariable<byte> _shownSlot = new NetworkVariable<byte>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private PlayerInventory _inventory;
        private PlayerIdentity _identity;
        private PlayerControls _controls;
        private PlayerController _controller;
        private PlayerLook _look;
        private Health _health;

        // Owner side.
        private int _selected;
        private float _nextBeamSend;
        private bool _sentBeam;
        private readonly float[] _localCooldown = new float[SlotCount];

        // Host side.
        private readonly float[] _cooldownUntil = new float[SlotCount];
        private readonly List<Bolt> _bolts = new List<Bolt>();
        private float _ichorExact;
        private float _regenAt;
        private bool _beamOn;
        private int _beamSlot;
        private Vector3 _beamAim;
        private float _beamSeen;
        private float _beamCharge;
        private float _nextTick;
        private float _nextReveal;
        private int _boltCounter;
        private bool _touchedSource;
        private float _aegisUntil;
        private float _warCryUntil;
        private float _nextAegisFlash;

        /// <summary>The person at this screen, or null.</summary>
        public static PlayerMagic Local { get; private set; }

        /// <summary>Bots only: where the bot is aiming right now.</summary>
        public Vector3 BotAimPoint { get; set; }

        public int Favor => _favor.Value;

        public float Ichor => _ichor.Value;

        public float IchorMax => SpellBook.IchorPool(_favor.Value) + (HasPassive(God.Hecate) ? SpellBook.HecateIchor : 0f);

        private float IchorRefill => SpellBook.IchorRefill(_favor.Value) * (HasPassive(God.Hecate) ? SpellBook.HecateRefill : 1f);

        /// <summary>True while this passive blessing's sigil sits in a spell slot.</summary>
        public bool HasPassive(God god)
        {
            return FindSlot(god) >= 0;
        }

        /// <summary>True when the slot holds a spell that can be cast (not empty, not a passive).</summary>
        public bool IsCastable(int slot)
        {
            God god = GetGod(slot);
            return god != God.None && !SpellBook.IsPassive(god);
        }

        /// <summary>Host only: Athena's shield is up.</summary>
        public bool AegisActive => Time.time < _aegisUntil;

        /// <summary>Host only: Ares's war cry is on.</summary>
        public bool WarCryActive => Time.time < _warCryUntil;

        // ---------- What spells do to hits (IHitModifier, host) ----------

        public bool TryStopHit(in HitInfo hit, out float damageShare)
        {
            damageShare = 1f;
            Vector3 from = -hit.Direction;
            from.y = 0f;
            if (!AegisActive || from.sqrMagnitude < 0.001f || Vector3.Angle(from, transform.forward) > SpellBook.AegisArc)
            {
                return false;
            }

            if (hit.IsMagic || hit.IsRanged)
            {
                if (Time.time >= _nextAegisFlash)
                {
                    _nextAegisFlash = Time.time + 0.2f;
                    BurstRpc(transform.position + Vector3.up * 1.1f + transform.forward * 0.8f, SpellBook.Get(God.Athena).Color, 0.9f);
                }

                return true;
            }

            damageShare = SpellBook.AegisMeleeShare;
            return false;
        }

        public float OutgoingWeaponMultiplier =>
            (WarCryActive ? SpellBook.WarCryDamage : 1f) * (HasPassive(God.Heracles) ? SpellBook.HeraclesDamage : 1f);

        public bool ResistsReactions => WarCryActive;

        /// <summary>Host only: soaked by Poseidon's wave (double from lightning, half from fire).</summary>
        public static bool IsSoaked(HitTarget target)
        {
            return target != null && SoakedUntil.TryGetValue(target, out float until) && Time.time < until;
        }

        private static bool InPuddle(Puddle puddle, Vector3 point)
        {
            Vector3 d = point - puddle.Position;
            return Mathf.Abs(d.y) < 2.2f && d.x * d.x + d.z * d.z <= puddle.Radius * puddle.Radius;
        }

        private static Puddle PuddleAt(Vector3 point)
        {
            foreach (Puddle puddle in Puddles)
            {
                if (Time.time < puddle.Until && InPuddle(puddle, point))
                {
                    return puddle;
                }
            }

            return null;
        }

        /// <summary>Host only: soaked by the wave, or standing in its puddle.</summary>
        public static bool IsWet(HitTarget target)
        {
            return IsSoaked(target) || (target != null && PuddleAt(target.LatestPosition) != null);
        }

        public int SelectedSlot => _selected;

        /// <summary>The chosen slot as every computer sees it (the owner's own choice on the owner's computer).</summary>
        public int ShownSlot => IsOwner ? _selected : _shownSlot.Value;

        public PlayerInventory Inventory => _inventory;

        /// <summary>Raised on every computer when a spell slot changes (equip, unequip, move).</summary>
        public event System.Action SlotsChanged;

        /// <summary>
        /// Raised on every computer for the body to show a spell: 0 a one-off cast, 1 a beam starts, 2 a beam ends.
        /// Looks only (<c>Characters/BeanAnimator</c> listens).
        /// </summary>
        public event System.Action<int> CastPose;

        /// <summary>The sigil in a slot, or null.</summary>
        public ItemDefinition GetSigil(int slot)
        {
            return slot >= 0 && slot < SlotCount && _slots != null && _slots.Count > slot
                ? _inventory.Database.Get(_slots[slot]) : null;
        }

        public God GetGod(int slot)
        {
            ItemDefinition item = GetSigil(slot);
            return item != null ? item.God : God.None;
        }

        /// <summary>The first slot holding this god's sigil, or -1.</summary>
        public int FindSlot(God god)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (GetGod(i) == god)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Owner side: picks the slot the cast key (F) will cast.</summary>
        public void Select(int slot)
        {
            if (slot >= 0 && slot < SlotCount)
            {
                _selected = slot;
            }
        }

        /// <summary>Owner's screen: seconds left on a slot's cooldown, for the HUD.</summary>
        public float GetCooldownLeft(int slot)
        {
            return Mathf.Max(0f, _localCooldown[slot] - Time.time);
        }

        private Vector3 Origin => _inventory.Position + Vector3.up * 1.3f;

        private void Awake()
        {
            _slots = new NetworkList<ushort>();
            _inventory = GetComponent<PlayerInventory>();
            _identity = GetComponent<PlayerIdentity>();
            _controls = GetComponent<PlayerControls>();
            _controller = GetComponent<PlayerController>();
            _look = GetComponent<PlayerLook>();
            _health = GetComponent<Health>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _slots.Clear();
                for (int i = 0; i < SlotCount; i++)
                {
                    _slots.Add(0);
                }

                _favor.Value = 1;
                _ichorExact = SpellBook.IchorPool(1);
                _ichor.Value = _ichorExact;
                _nextReveal = Time.time + _revealEvery;
                _inventory.ServerItemAdded += HandleItemAdded;
            }

            if (IsOwner && !_identity.IsBot)
            {
                Local = this;
            }

            if (GetComponent<SigilGlow>() == null)
            {
                gameObject.AddComponent<SigilGlow>();
            }

            _slots.OnListChanged += HandleSlotsChanged;
        }

        private void HandleSlotsChanged(NetworkListEvent<ushort> change)
        {
            SlotsChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            _slots.OnListChanged -= HandleSlotsChanged;
            if (Local == this)
            {
                Local = null;
            }

            if (IsServer)
            {
                _inventory.ServerItemAdded -= HandleItemAdded;
            }

            if (IsOwner && _controller != null)
            {
                _controller.MagicSpeedMultiplier = 1f;
            }
        }

        // ---------- Equipping ----------

        /// <summary>
        /// Owner's screen: puts the sigil in this pouch square on a spell slot: the slot given, else the first free
        /// one, else the selected one (its old sigil goes back to the pouch).
        /// </summary>
        public void RequestEquip(int pouchIndex, int slot = -1)
        {
            if (IsOwner)
            {
                EquipRpc(pouchIndex, slot, _selected);
            }
        }

        /// <summary>Owner's screen: moves a sigil to another spell slot (swapping with what is there).</summary>
        public void RequestMove(int from, int to)
        {
            if (IsOwner && from != to && from >= 0 && from < SlotCount && to >= 0 && to < SlotCount)
            {
                MoveRpc(from, to);
            }
        }

        /// <summary>Owner's screen: throws the sigil on this slot onto the ground.</summary>
        public void RequestDrop(int slot)
        {
            if (IsOwner && GetSigil(slot) != null)
            {
                DropRpc(slot);
            }
        }

        /// <summary>Owner's screen: takes the sigil off this slot, back into the pouch.</summary>
        public void RequestUnequip(int slot)
        {
            if (IsOwner)
            {
                UnequipRpc(slot);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void EquipRpc(int pouchIndex, int slot, int selected)
        {
            ItemStack stack = _inventory.GetPouchStack(pouchIndex);
            ServerEquip(_inventory.Database.Get(stack.ItemId), slot, selected);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void MoveRpc(int from, int to)
        {
            if (from < 0 || from >= SlotCount || to < 0 || to >= SlotCount || from == to || _health.IsDead)
            {
                return;
            }

            (_slots[from], _slots[to]) = (_slots[to], _slots[from]);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DropRpc(int slot)
        {
            ItemDefinition item = GetSigil(slot);
            if (item == null || _health.IsDead || _inventory.IsLocked)
            {
                return;
            }

            _slots[slot] = 0;
            _inventory.ServerThrow(item, 1);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void UnequipRpc(int slot)
        {
            ServerUnequip(slot);
        }

        // Host only: a new sigil (picked up, bought) goes straight onto a free spell slot. It never replaces one.
        private void HandleItemAdded(ItemDefinition item)
        {
            if (item != null && item.IsSigil && FindSlot(item.God) < 0 && FindSlot(God.None) >= 0)
            {
                ServerEquip(item);
            }
        }

        /// <summary>
        /// Host only: equips a sigil from the pouch on `slot` (-1: the first free slot, else `selected`, the slot the
        /// owner has chosen; the host does not know the owner's choice otherwise).
        /// </summary>
        public bool ServerEquip(ItemDefinition item, int slot = -1, int selected = -1)
        {
            if (!IsServer || item == null || !item.IsSigil || _health.IsDead || FindSlot(item.God) >= 0)
            {
                return false;
            }

            if (slot >= SlotCount)
            {
                slot = -1;
            }

            for (int i = 0; i < SlotCount && slot < 0; i++)
            {
                if (_slots[i] == 0)
                {
                    slot = i;
                }
            }

            if (slot < 0)
            {
                slot = Mathf.Clamp(selected >= 0 ? selected : _selected, 0, SlotCount - 1);
            }

            if (!_inventory.TryRemove(item, 1))
            {
                return false;
            }

            ItemDefinition old = GetSigil(slot);
            _slots[slot] = _inventory.Database.GetId(item);
            if (old != null)
            {
                _inventory.Add(old, 1, false);
            }

            EquipEffectRpc();
            return true;
        }

        /// <summary>Host only: takes a sigil off and puts it back in the pouch.</summary>
        public bool ServerUnequip(int slot)
        {
            ItemDefinition item = GetSigil(slot);
            if (!IsServer || item == null)
            {
                return false;
            }

            _slots[slot] = 0;
            _inventory.Add(item, 1, false);
            return true;
        }

        /// <summary>Host only: empties the spell slots and returns what was there (dropped on death).</summary>
        public List<ItemStack> TakeEquipped()
        {
            List<ItemStack> taken = new List<ItemStack>();
            if (!IsServer)
            {
                return taken;
            }

            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i] != 0)
                {
                    taken.Add(new ItemStack(_slots[i], 1));
                    _slots[i] = 0;
                }
            }

            StopBeam();
            return taken;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void EquipEffectRpc()
        {
            MagicVisuals.Burst(transform.position + Vector3.up * 1.2f, new Color(1f, 0.9f, 0.6f), 0.8f);
            SurvivalGame.Audio.Sfx.Play("sfx_sigil_equip", transform.position + Vector3.up);
        }

        // ---------- Favor and ichor (host) ----------

        public void ServerAddFavor(int amount)
        {
            if (IsServer && amount != 0)
            {
                _favor.Value = (byte)Mathf.Clamp(_favor.Value + amount, 1, 5);
            }
        }

        /// <summary>Host only: everyone alive and in the match gains one Favor (a new trial begins).</summary>
        public static void ServerAddFavorToAll(int amount)
        {
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                PlayerMagic magic = player.GetComponent<PlayerMagic>();
                Health health = player.GetComponent<Health>();
                if (magic != null && magic.IsServer && magic.IsSpawned && health != null && !health.IsDead)
                {
                    magic.ServerAddFavor(amount);
                    magic.FavorMessageRpc("The gods favor you. Favor +" + amount);
                }
            }
        }

        public void ServerSetFavor(int favor)
        {
            if (IsServer)
            {
                _favor.Value = (byte)Mathf.Clamp(favor, 1, 5);
            }
        }

        /// <summary>Host only: fills the ichor pool (developer tools).</summary>
        public void ServerFillIchor()
        {
            if (IsServer)
            {
                _ichorExact = IchorMax;
                _ichor.Value = _ichorExact;
                for (int i = 0; i < SlotCount; i++)
                {
                    _cooldownUntil[i] = 0f;
                }
            }
        }

        /// <summary>Host only: new round: no sigils, Favor 1, full ichor.</summary>
        public static void ServerResetAll()
        {
            Vines.Clear();
            Puddles.Clear();
            SoakedUntil.Clear();
            SigilPlacer.Reset();
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                PlayerMagic magic = player.GetComponent<PlayerMagic>();
                if (magic != null && magic.IsServer && magic.IsSpawned)
                {
                    magic.TakeEquipped();
                    magic._favor.Value = 1;
                    magic._touchedSource = false;
                    magic._aegisUntil = 0f;
                    magic._warCryUntil = 0f;
                    magic._ichorExact = SpellBook.IchorPool(1);
                    magic._ichor.Value = magic._ichorExact;
                    magic._bolts.Clear();
                    for (int i = 0; i < SlotCount; i++)
                    {
                        magic._cooldownUntil[i] = 0f;
                    }
                }
            }
        }

        // ---------- The owner's keys ----------

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsOwner)
            {
                ReadKeys();
            }

            if (IsServer)
            {
                ServerUpdate();
            }
        }

        private void ReadKeys()
        {
            bool human = _identity.IsLocalHuman;
            // Not while a menu has the mouse, or while the mouse turns a puzzle mirror.
            bool canAct = !_health.IsDead && (!human || (_look.HasControl && !_look.IsMenuOpen && !_look.IsLookTaken));

            if (_controls.CycleSpell.WasPressedThisFrame && canAct)
            {
                for (int step = 1; step <= SlotCount; step++)
                {
                    int next = (_selected + step) % SlotCount;
                    if (IsCastable(next))
                    {
                        _selected = next;
                        break;
                    }
                }
            }

            if (!IsCastable(_selected))
            {
                for (int i = 0; i < SlotCount; i++)
                {
                    if (IsCastable(i))
                    {
                        _selected = i;
                        break;
                    }
                }
            }

            if (_shownSlot.Value != _selected)
            {
                _shownSlot.Value = (byte)_selected;
            }

            SpellBook.Spell spell = SpellBook.Get(GetGod(_selected));
            bool channeling = false;
            if (spell.God != God.None && spell.Kind != SpellKind.Passive && canAct)
            {
                Vector3 aim = human ? ComputeAimPoint() : BotAimPoint;
                if (spell.Kind == SpellKind.Beam)
                {
                    channeling = _controls.CastSpell.IsPressed && _ichor.Value > 1f;
                    if (channeling && Time.time >= _nextBeamSend)
                    {
                        _nextBeamSend = Time.time + 0.05f;
                        BeamRpc(_selected, aim, true);
                        _sentBeam = true;
                    }
                }
                else if (_controls.CastSpell.WasPressedThisFrame && Time.time >= _localCooldown[_selected])
                {
                    _localCooldown[_selected] = Time.time + spell.Cooldown;
                    Vector2 move = _controller.MoveInput;
                    Vector3 world = Quaternion.Euler(0f, _look.CameraYaw, 0f) * new Vector3(move.x, 0f, move.y);
                    CastRpc(_selected, aim, world);
                }
            }

            if (_sentBeam && !channeling)
            {
                _sentBeam = false;
                BeamRpc(_selected, Vector3.zero, false);
            }

            float swift = HasPassive(God.Atalanta) ? SpellBook.AtalantaSpeed : 1f;
            _controller.MagicSpeedMultiplier = (channeling ? _beamWalkShare : 1f) * swift;
        }

        // The point under the crosshair: where the camera ray first meets something that is not this player.
        private Vector3 ComputeAimPoint()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return Origin + transform.forward * 20f;
            }

            Ray ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            RaycastHit[] hits = Physics.RaycastAll(ray, 80f, ~0, QueryTriggerInteraction.Ignore);
            float best = 80f;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.distance > best)
                {
                    continue;
                }

                best = hit.distance;
            }

            return ray.GetPoint(best);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void BeamRpc(int slot, Vector3 aim, bool active)
        {
            ServerBeam(slot, aim, active);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CastRpc(int slot, Vector3 aim, Vector3 moveDirection)
        {
            ServerCast(slot, aim, moveDirection);
        }

        // ---------- Casting (host) ----------

        private bool CanUse(int slot, out SpellBook.Spell spell)
        {
            spell = SpellBook.Get(slot >= 0 && slot < SlotCount ? GetGod(slot) : God.None);
            return IsServer && !_health.IsDead && spell.God != God.None && spell.Kind != SpellKind.Passive;
        }

        private Vector3 AimDirection(Vector3 aim)
        {
            Vector3 direction = aim - Origin;
            return direction.sqrMagnitude < 0.25f ? transform.forward : direction.normalized;
        }

        /// <summary>Host only: starts or stops a beam; the owner repeats it while R is held.</summary>
        public void ServerBeam(int slot, Vector3 aim, bool active)
        {
            if (!CanUse(slot, out SpellBook.Spell spell) || spell.Kind != SpellKind.Beam)
            {
                StopBeam();
                return;
            }

            if (!active)
            {
                StopBeam();
                return;
            }

            if (!Health.DamageEnabled || Time.time < _cooldownUntil[slot] || _ichorExact < 1f)
            {
                return;
            }

            if (!_beamOn)
            {
                _beamCharge = 0f;
                _nextTick = Time.time;
            }

            if (!_beamOn)
            {
                CastPoseRpc(1);
            }

            _beamOn = true;
            _beamSlot = slot;
            _beamAim = aim;
            _beamSeen = Time.time;
        }

        private void StopBeam()
        {
            if (_beamOn)
            {
                _beamOn = false;
                _cooldownUntil[_beamSlot] = Time.time + SpellBook.Get(GetGod(_beamSlot)).Cooldown;
                _regenAt = Time.time + _refillDelay;
                EndBeamRpc();
                CastPoseRpc(2);
            }
        }

        /// <summary>Host only: a bolt or a tactical spell, once.</summary>
        public void ServerCast(int slot, Vector3 aim, Vector3 moveDirection)
        {
            if (!CanUse(slot, out SpellBook.Spell spell) || spell.Kind == SpellKind.Beam ||
                Time.time < _cooldownUntil[slot] || _ichorExact < spell.Cost)
            {
                return;
            }

            // Nothing hostile in the peaceful parts of a match; a step is harmless.
            if (!Health.DamageEnabled && spell.God != God.Hermes)
            {
                return;
            }

            Vector3 direction = AimDirection(aim);
            bool done = false;
            switch (spell.God)
            {
                case God.Apollo:
                    FireBolt(spell, direction);
                    done = true;
                    break;
                case God.Hermes:
                    done = Blink(spell, moveDirection);
                    break;
                case God.Demeter:
                    done = CastVines(spell, direction, aim);
                    break;
                case God.Artemis:
                    FireBolt(spell, direction);
                    done = true;
                    break;
                case God.Athena:
                    _aegisUntil = Time.time + SpellBook.AegisSeconds;
                    AegisRpc(SpellBook.AegisSeconds);
                    done = true;
                    break;
                case God.Ares:
                    done = WarCry(spell);
                    break;
                case God.Poseidon:
                    done = TidalWave(spell, direction);
                    break;
            }

            if (done)
            {
                CastPoseRpc(0);
                _ichorExact -= spell.Cost;
                _cooldownUntil[slot] = Time.time + spell.Cooldown;
                _regenAt = Time.time + _refillDelay;
            }
        }

        private float DamageMultiplier => SpellBook.DamageMultiplier(_favor.Value);

        private void ServerUpdate()
        {
            // Beam channel: stops when the owner stops asking, or the ichor runs out.
            if (_beamOn)
            {
                SpellBook.Spell spell = SpellBook.Get(GetGod(_beamSlot));
                _ichorExact = Mathf.Max(0f, _ichorExact - spell.Cost * Time.deltaTime);
                _regenAt = Time.time + _refillDelay;
                if (_health.IsDead || _ichorExact <= 0f || Time.time - _beamSeen > 0.3f || spell.God == God.None ||
                    !Health.DamageEnabled)
                {
                    StopBeam();
                }
                else if (Time.time >= _nextTick)
                {
                    float dt = _beamTick;
                    _nextTick = Time.time + dt;
                    if (spell.God == God.Hephaestus)
                    {
                        TickFire(spell, dt);
                    }
                    else if (spell.God == God.Zeus)
                    {
                        TickLightning(spell, dt);
                    }
                    else if (spell.God == God.Hades)
                    {
                        TickDrain(spell, dt);
                    }
                }
            }
            else if (Time.time >= _regenAt)
            {
                _ichorExact = Mathf.Min(IchorMax, _ichorExact + IchorRefill * Time.deltaTime);
            }

            // Asclepius: slow healing while equipped.
            if (HasPassive(God.Asclepius) && !_health.IsDead && _health.Current < _health.Max)
            {
                _health.Heal(SpellBook.AsclepiusHealPerSecond * Time.deltaTime);
            }

            _ichorExact = Mathf.Min(_ichorExact, IchorMax);
            if (Mathf.Abs(_ichorExact - _ichor.Value) >= 1f || (_ichorExact >= IchorMax && _ichor.Value != _ichorExact))
            {
                _ichor.Value = _ichorExact;
            }

            UpdateBolts();
            UpdateVines();
            UpdatePuddles();
            UpdateReveal();
            UpdateSource();
        }

        // ---------- Targets ----------

        private bool IsValidTarget(HitTarget target)
        {
            if (target == null || target.Health == null || target.Health.IsDead || target.gameObject == gameObject)
            {
                return false;
            }

            if (target is PlayerHitTarget)
            {
                PlayerIdentity other = target.GetComponent<PlayerIdentity>();
                return other != null && _identity.IsEnemyOf(other);
            }

            return true;
        }

        private static Vector3 CenterOf(HitTarget target)
        {
            return target.LatestPosition + Vector3.up * (target.Height * 0.5f);
        }

        private bool CanSee(Vector3 from, Vector3 to, HitTarget target)
        {
            return !Physics.Linecast(from, to, out RaycastHit hit, _wallMask, QueryTriggerInteraction.Ignore) ||
                hit.collider.transform.IsChildOf(transform) ||
                (target != null && hit.collider.transform.IsChildOf(target.transform));
        }

        private float Hurt(HitTarget target, float damage, Vector3 direction, HitReaction reaction, string source = "Spell",
            float knockback = 0f)
        {
            HitInfo hit = new HitInfo(damage, direction, knockback, false, 0f, reaction, true);
            HitOutcome outcome = target.ReceiveHit(hit, out float dealt);
            if (outcome != HitOutcome.Ignored)
            {
                CreditRewards.RecordHit(target, _identity);
                SurvivalGame.Stats.MatchStats.RecordDamage(_identity, target, dealt, source);
                return dealt;
            }

            return 0f;
        }

        // ---------- Hephaestus: the flamethrower ----------

        private void TickFire(SpellBook.Spell spell, float dt)
        {
            Vector3 origin = Origin;
            Vector3 direction = AimDirection(_beamAim);
            bool hitAny = false;
            foreach (HitTarget target in new List<HitTarget>(HitTarget.All))
            {
                if (!IsValidTarget(target))
                {
                    continue;
                }

                Vector3 center = CenterOf(target);
                Vector3 to = center - origin;
                if (to.magnitude > spell.Range + target.Radius || Vector3.Angle(direction, to) > 22f ||
                    !CanSee(origin, center, target))
                {
                    continue;
                }

                hitAny = true;
                float build = 0.6f + 0.8f * Mathf.Clamp01(_beamCharge / _fullCharge);
                float wet = IsSoaked(target) ? SpellBook.SoakedFire : 1f;
                Hurt(target, spell.Damage * DamageMultiplier * build * dt * wet, direction, HitReaction.None, spell.Name);
            }

            foreach (VineZone zone in new List<VineZone>(Vines))
            {
                Vector3 to = zone.Position + Vector3.up - origin;
                if (to.magnitude <= spell.Range + _vineRadius && Vector3.Angle(direction, to) <= 30f)
                {
                    Burn(zone);
                    hitAny = true;
                }
            }

            _beamCharge = hitAny ? _beamCharge + dt : Mathf.Max(0f, _beamCharge - dt * 2f);
            Vector3 end = origin + direction * spell.Range;
            if (Physics.Raycast(origin, direction, out RaycastHit wall, spell.Range, _wallMask, QueryTriggerInteraction.Ignore) &&
                !wall.collider.transform.IsChildOf(transform))
            {
                end = wall.point;
            }

            BeamEffectRpc(God.Hephaestus, origin + direction * 0.6f, end, Vector3.zero, false);
        }

        // ---------- Zeus: the lightning beam ----------

        private void TickLightning(SpellBook.Spell spell, float dt)
        {
            Vector3 origin = Origin;
            Vector3 direction = AimDirection(_beamAim);
            Vector3 end = origin + direction * spell.Range;
            HitTarget primary = null;
            float nearest = spell.Range;

            foreach (RaycastHit hit in Physics.SphereCastAll(origin + direction * 0.5f, 0.35f, direction, spell.Range,
                ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest)
                {
                    continue;
                }

                HitTarget target = hit.collider.GetComponentInParent<HitTarget>();
                if (target != null && !IsValidTarget(target))
                {
                    continue;
                }

                nearest = hit.distance;
                end = origin + direction * (hit.distance + 0.5f);
                primary = target;
            }

            Vector3 arcFrom = Vector3.zero;
            bool arc = false;
            if (primary != null)
            {
                _beamCharge += dt;
                float build = 0.6f + 0.8f * Mathf.Clamp01(_beamCharge / _fullCharge);
                bool stun = _beamCharge >= _fullCharge;
                HitReaction reaction = stun ? HitReaction.Stagger : HitReaction.None;
                float wet = IsWet(primary) ? SpellBook.SoakedLightning : 1f;
                Hurt(primary, spell.Damage * DamageMultiplier * build * dt * wet, direction, reaction, spell.Name);
                Puddle standing = PuddleAt(primary.LatestPosition);
                if (standing != null)
                {
                    Electrocute(standing, primary, spell.Damage * DamageMultiplier * build * dt * SpellBook.PuddleShock, direction, reaction);
                }
                Vector3 center = CenterOf(primary);
                end = center;

                HitTarget second = null;
                float bestDistance = 9f;
                foreach (HitTarget candidate in HitTarget.All)
                {
                    if (candidate == primary || !IsValidTarget(candidate))
                    {
                        continue;
                    }

                    float distance = Vector3.Distance(center, CenterOf(candidate));
                    if (distance < bestDistance && CanSee(center, CenterOf(candidate), candidate))
                    {
                        second = candidate;
                        bestDistance = distance;
                    }
                }

                if (second != null)
                {
                    float wetSecond = IsWet(second) ? SpellBook.SoakedLightning : 1f;
                    Hurt(second, spell.Damage * DamageMultiplier * build * dt * 0.5f * wetSecond, direction, reaction, spell.Name);
                    arc = true;
                    arcFrom = CenterOf(second);
                }

                if (stun)
                {
                    // The stun comes once, then the charge builds again.
                    if (primary is MobHitTarget mob)
                    {
                        mob.Brain.Stagger(1.2f);
                    }

                    _beamCharge = _fullCharge * 0.35f;
                    BurstRpc(center, spell.Color, 1.6f);
                }
            }
            else
            {
                _beamCharge = Mathf.Max(0f, _beamCharge - dt * 2f);

                // Lightning into the water itself: everyone standing in it is shocked.
                Puddle water = PuddleAt(end);
                if (water != null)
                {
                    Electrocute(water, null, spell.Damage * DamageMultiplier * dt * SpellBook.PuddleShock, direction, HitReaction.None);
                }
            }

            BeamEffectRpc(God.Zeus, origin + direction * 0.6f, end, arcFrom, arc);
        }

        // ---------- Apollo: the bolt ----------

        private void FireBolt(SpellBook.Spell spell, Vector3 direction)
        {
            const float speed = 38f;
            Bolt bolt = new Bolt
            {
                Id = (int)NetworkObjectId * 1000 + (_boltCounter++ % 1000),
                Position = Origin + direction * 0.7f,
                Velocity = direction * speed,
                Until = Time.time + spell.Range / speed,
                Damage = spell.Damage * DamageMultiplier,
                God = spell.God,
            };
            _bolts.Add(bolt);
            BoltRpc(bolt.Id, spell.God, bolt.Position, bolt.Velocity, spell.Range / speed);
        }

        private void UpdateBolts()
        {
            for (int i = _bolts.Count - 1; i >= 0; i--)
            {
                Bolt bolt = _bolts[i];
                Vector3 next = bolt.Position + bolt.Velocity * Time.deltaTime;
                HitTarget hitTarget = null;
                float bestSqr = float.MaxValue;
                foreach (HitTarget target in HitTarget.All)
                {
                    if (!IsValidTarget(target))
                    {
                        continue;
                    }

                    Vector3 feet = target.LatestPosition;
                    float reach = target.Radius + 0.35f;
                    float sqr = SegmentMath.SqrDistance(bolt.Position, next, feet + Vector3.up * 0.2f,
                        feet + Vector3.up * target.Height);
                    if (sqr <= reach * reach && sqr < bestSqr)
                    {
                        hitTarget = target;
                        bestSqr = sqr;
                    }
                }

                bool wall = Physics.Linecast(bolt.Position, next, out RaycastHit wallHit, _wallMask, QueryTriggerInteraction.Ignore) &&
                    !wallHit.collider.transform.IsChildOf(transform) && wallHit.collider.GetComponentInParent<HitTarget>() == null;
                if (hitTarget != null)
                {
                    Hurt(hitTarget, bolt.Damage, bolt.Velocity.normalized, HitReaction.Flinch, SpellBook.Get(bolt.God).Name);
                    if (bolt.God == God.Artemis)
                    {
                        NetworkObject marked = hitTarget.GetComponentInParent<NetworkObject>();
                        if (marked != null && marked.IsSpawned)
                        {
                            MarkRpc(marked, hitTarget.Height, SpellBook.ArtemisMarkSeconds);
                        }
                    }
                    ImpactRpc(bolt.Id, bolt.God, CenterOf(hitTarget));
                    _bolts.RemoveAt(i);
                }
                else if (wall)
                {
                    ImpactRpc(bolt.Id, bolt.God, wallHit.point);
                    _bolts.RemoveAt(i);
                }
                else if (Time.time >= bolt.Until)
                {
                    ImpactRpc(bolt.Id, bolt.God, next);
                    _bolts.RemoveAt(i);
                }
                else
                {
                    bolt.Position = next;
                }
            }
        }

        // ---------- Ares: the war cry ----------

        private bool WarCry(SpellBook.Spell spell)
        {
            _warCryUntil = Time.time + SpellBook.WarCrySeconds;
            Vector3 center = _inventory.Position;
            foreach (HitTarget target in new List<HitTarget>(HitTarget.All))
            {
                if (!IsValidTarget(target) || (target.LatestPosition - center).sqrMagnitude > spell.Range * spell.Range)
                {
                    continue;
                }

                Vector3 away = target.LatestPosition - center;
                away.y = 0f;
                Hurt(target, 0f, away.normalized, HitReaction.Flinch, spell.Name);
                if (target is MobHitTarget mob)
                {
                    mob.Brain.Stagger(0.5f);
                }
            }

            WarCryRpc(SpellBook.WarCrySeconds, spell.Range);
            return true;
        }

        // ---------- Poseidon: the wave ----------

        private bool TidalWave(SpellBook.Spell spell, Vector3 direction)
        {
            Vector3 flat = new Vector3(direction.x, 0f, direction.z);
            flat = flat.sqrMagnitude > 0.001f ? flat.normalized : transform.forward;
            Vector3 origin = Origin;
            foreach (HitTarget target in new List<HitTarget>(HitTarget.All))
            {
                if (!IsValidTarget(target))
                {
                    continue;
                }

                Vector3 to = target.LatestPosition - _inventory.Position;
                to.y = 0f;
                if (to.magnitude > spell.Range + target.Radius || Vector3.Angle(flat, to) > SpellBook.WaveArc + 10f ||
                    !CanSee(origin, CenterOf(target), target))
                {
                    continue;
                }

                Hurt(target, spell.Damage * DamageMultiplier, flat, HitReaction.Knockdown, spell.Name, SpellBook.WaveKnockback);
                if (target is MobHitTarget mob)
                {
                    mob.Brain.Stagger(1.4f);
                }

                // The water puts out a flamethrower and soaks whoever it hits.
                PlayerMagic other = target.GetComponent<PlayerMagic>();
                if (other != null && other._beamOn && other.GetGod(other._beamSlot) == God.Hephaestus)
                {
                    other.StopBeam();
                }

                SoakedUntil[target] = Time.time + SpellBook.SoakSeconds;
                NetworkObject soaked = target.GetComponentInParent<NetworkObject>();
                if (soaked != null && soaked.IsSpawned)
                {
                    SoakRpc(soaked, SpellBook.SoakSeconds);
                }
            }

            // Vines in the wave's path are washed away too (no burn).
            foreach (VineZone zone in new List<VineZone>(Vines))
            {
                Vector3 to = zone.Position - _inventory.Position;
                to.y = 0f;
                if (to.magnitude <= spell.Range && Vector3.Angle(flat, to) <= SpellBook.WaveArc + 10f)
                {
                    Vines.Remove(zone);
                    BurnVinesRpc(zone.Id, zone.Position, false);
                }
            }

            // Where the wave lands, it leaves a puddle that slows mobs and carries lightning.
            Vector3 landing = _inventory.Position + flat * (spell.Range * 0.72f);
            landing.y = Physics.Raycast(new Vector3(landing.x, _inventory.Position.y + 1.2f, landing.z), Vector3.down, out RaycastHit floor, 6f, ~0, QueryTriggerInteraction.Ignore)
                ? floor.point.y : _inventory.Position.y;
            Puddles.Add(new Puddle { Position = landing, Radius = SpellBook.PuddleRadius, Until = Time.time + SpellBook.PuddleSeconds });
            PuddleRpc(landing, SpellBook.PuddleRadius, SpellBook.PuddleSeconds);

            WaveRpc(_inventory.Position, flat, spell.Range);
            return true;
        }

        private void UpdatePuddles()
        {
            // The list is shared by every player, so only the first update of a frame runs it.
            if (_puddlesFrame == Time.frameCount)
            {
                return;
            }

            _puddlesFrame = Time.frameCount;
            for (int i = Puddles.Count - 1; i >= 0; i--)
            {
                if (Time.time >= Puddles[i].Until)
                {
                    Puddles.RemoveAt(i);
                    continue;
                }

                foreach (HitTarget target in HitTarget.All)
                {
                    if (target is MobHitTarget mob && !mob.Health.IsDead && InPuddle(Puddles[i], target.LatestPosition))
                    {
                        mob.Brain.Wade(0.35f);
                    }
                }
            }
        }

        // Lightning into a puddle (or onto someone standing in one) shocks everyone in that puddle.
        private void Electrocute(Puddle puddle, HitTarget skip, float damage, Vector3 direction, HitReaction reaction)
        {
            bool zap = Time.time >= puddle.NextZap;
            if (zap)
            {
                puddle.NextZap = Time.time + 0.2f;
            }

            foreach (HitTarget target in new List<HitTarget>(HitTarget.All))
            {
                if (target == skip || !IsValidTarget(target) || !InPuddle(puddle, target.LatestPosition))
                {
                    continue;
                }

                Hurt(target, damage, direction, reaction, "Shocked water");
                if (zap)
                {
                    BurstRpc(CenterOf(target), SpellBook.Get(God.Zeus).Color, 1.1f);
                }
            }

            if (zap)
            {
                BurstRpc(puddle.Position + Vector3.up * 0.2f, SpellBook.Get(God.Zeus).Color, puddle.Radius * 0.6f);
            }
        }

        // ---------- Hades: the drain ----------

        private void TickDrain(SpellBook.Spell spell, float dt)
        {
            Vector3 origin = Origin;
            Vector3 direction = AimDirection(_beamAim);
            Vector3 end = origin + direction * spell.Range;
            HitTarget primary = null;
            float nearest = spell.Range;
            foreach (RaycastHit hit in Physics.SphereCastAll(origin + direction * 0.5f, 0.4f, direction, spell.Range,
                ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest)
                {
                    continue;
                }

                HitTarget target = hit.collider.GetComponentInParent<HitTarget>();
                if (target != null && !IsValidTarget(target))
                {
                    continue;
                }

                nearest = hit.distance;
                end = origin + direction * (hit.distance + 0.5f);
                primary = target;
            }

            if (primary != null)
            {
                _beamCharge += dt;
                float dealt = Hurt(primary, spell.Damage * DamageMultiplier * dt, direction, HitReaction.None, spell.Name);
                if (dealt > 0f)
                {
                    _health.Heal(dealt * SpellBook.DrainHealShare);
                }

                end = CenterOf(primary);
            }
            else
            {
                _beamCharge = Mathf.Max(0f, _beamCharge - dt * 2f);
            }

            BeamEffectRpc(God.Hades, origin + direction * 0.6f, end, Vector3.zero, false);
        }

        // ---------- Hermes: the blink ----------

        private bool Blink(SpellBook.Spell spell, Vector3 moveDirection)
        {
            moveDirection.y = 0f;
            Vector3 direction = moveDirection.sqrMagnitude > 0.01f ? moveDirection.normalized : transform.forward;
            Vector3 start = _inventory.Position;
            float distance = spell.Range;
            RaycastHit[] hits = Physics.CapsuleCastAll(start + Vector3.up * 0.5f, start + Vector3.up * 1.4f, 0.3f,
                direction, distance + 0.5f, _wallMask, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<HitTarget>() == null)
                {
                    distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - 0.2f));
                }
            }

            if (distance < 1.5f)
            {
                return false;
            }

            Vector3 destination = start + direction * distance;
            BurstRpc(start + Vector3.up, spell.Color, 1.2f);
            BurstRpc(destination + Vector3.up, spell.Color, 1.2f);
            SoundRpc("sfx_spell_blink", start + Vector3.up);
            BlinkRpc(destination);
            return true;
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void BlinkRpc(Vector3 destination)
        {
            _controller.Teleport(destination, transform.rotation, true);
            if (_identity.IsLocalHuman)
            {
                SurvivalGame.CameraRig.LocalPlayerCamera.Snap();
            }
        }

        // ---------- Demeter: vines ----------

        private bool CastVines(SpellBook.Spell spell, Vector3 direction, Vector3 aim)
        {
            Vector3 origin = Origin;
            HitTarget best = null;
            float bestAngle = 20f;
            foreach (HitTarget target in HitTarget.All)
            {
                if (!IsValidTarget(target))
                {
                    continue;
                }

                Vector3 to = CenterOf(target) - origin;
                float angle = Vector3.Angle(direction, to);
                if (to.magnitude <= spell.Range && angle < bestAngle && CanSee(origin, CenterOf(target), target))
                {
                    best = target;
                    bestAngle = angle;
                }
            }

            Vector3 point;
            if (best != null)
            {
                point = best.LatestPosition;
            }
            else if ((aim - origin).magnitude <= spell.Range)
            {
                point = aim;
            }
            else
            {
                return false;
            }

            VineZone zone = new VineZone { Id = ++_vineIds, Position = point, Until = Time.time + _vineLifetime };
            foreach (HitTarget target in HitTarget.All)
            {
                if (IsValidTarget(target) && (target.LatestPosition - point).sqrMagnitude <= _vineRadius * _vineRadius)
                {
                    zone.Held.Add(target);
                    Root(target, _rootSeconds);
                    Hurt(target, spell.Damage * DamageMultiplier * 0.25f, Vector3.zero, HitReaction.None, spell.Name);
                }
            }

            Vines.Add(zone);
            VinesRpc(zone.Id, point, _vineRadius, _vineLifetime);
            return true;
        }

        private static void Root(HitTarget target, float seconds)
        {
            if (target is PlayerHitTarget)
            {
                PlayerMagic magic = target.GetComponent<PlayerMagic>();
                if (magic != null)
                {
                    magic.RootRpc(seconds);
                }
            }
            else if (target is MobHitTarget mob && seconds > 0f)
            {
                mob.Brain.Stagger(seconds);
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void RootRpc(float seconds)
        {
            _controller.Root(seconds);
        }

        // Fire on vines: they burn away, the ones they held are hurt and let go.
        private void Burn(VineZone zone)
        {
            if (!Vines.Remove(zone))
            {
                return;
            }

            foreach (HitTarget target in zone.Held)
            {
                if (target != null && IsValidTarget(target))
                {
                    Hurt(target, _burnDamage * DamageMultiplier, Vector3.zero, HitReaction.Flinch, "Burning vines");
                    Root(target, 0f);
                    BurstRpc(CenterOf(target), SpellBook.Get(God.Hephaestus).Color, 1.4f);
                }
            }

            BurnVinesRpc(zone.Id, zone.Position, true);
        }

        private void UpdateVines()
        {
            // The list is shared by every player, so only the first update of a frame tidies it.
            if (_vinesFrame == Time.frameCount)
            {
                return;
            }

            _vinesFrame = Time.frameCount;
            for (int i = Vines.Count - 1; i >= 0; i--)
            {
                if (Time.time >= Vines[i].Until)
                {
                    BurnVinesRpc(Vines[i].Id, Vector3.zero, false);
                    Vines.RemoveAt(i);
                }
            }
        }

        // ---------- The satyr's Magic Source ----------

        private void UpdateSource()
        {
            if (_touchedSource || _health.IsDead)
            {
                return;
            }

            foreach (SurvivalGame.World.MagicSource source in SurvivalGame.World.MagicSource.All)
            {
                if (source != null && (source.transform.position - _inventory.Position).sqrMagnitude < 3f * 3f)
                {
                    _touchedSource = true;
                    ServerAddFavor(1);
                    BurstRpc(_inventory.Position + Vector3.up, new Color(0.2f, 1f, 0.35f), 2f);
                    FavorMessageRpc("The Magic Source blesses you. Favor +1");
                    return;
                }
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void FavorMessageRpc(string text)
        {
            SpellHud.Notice(text);
        }

        // ---------- The Unique sigil ----------

        private void UpdateReveal()
        {
            if (Time.time < _nextReveal)
            {
                return;
            }

            _nextReveal = Time.time + _revealEvery;
            bool holds = false;
            foreach (ItemDefinition item in _inventory.Database.Items)
            {
                if (item != null && item.IsSigil && item.SigilClass == SigilClass.Unique &&
                    (_inventory.GetCount(item) > 0 || FindSlot(item.God) >= 0))
                {
                    holds = true;
                }
            }

            if (holds && !_health.IsDead)
            {
                RevealRpc(_revealSeconds);
            }
        }

        // ---------- What everyone sees ----------

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BeamEffectRpc(God god, Vector3 from, Vector3 to, Vector3 arcFrom, bool hasArc)
        {
            MagicVisuals.Beam(NetworkObjectId, god, from, to, arcFrom, hasArc);
            // Beams tick often: one burst of their sound about twice a second.
            if (Time.time >= _beamSoundAt)
            {
                _beamSoundAt = Time.time + 0.45f;
                SurvivalGame.Audio.Sfx.Play(god == God.Zeus ? "sfx_spell_lightning" : god == God.Hades ? "sfx_spell_drain" : "sfx_spell_fire", from);
            }
        }

        private float _beamSoundAt;

        /// <summary>A one-off sound for everyone at a point (spells whose look has no RPC of its own).</summary>
        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void SoundRpc(string id, Vector3 point)
        {
            SurvivalGame.Audio.Sfx.Play(id, point);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void CastPoseRpc(int kind)
        {
            CastPose?.Invoke(kind);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void EndBeamRpc()
        {
            MagicVisuals.EndBeam(NetworkObjectId);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BoltRpc(int id, God god, Vector3 position, Vector3 velocity, float life)
        {
            MagicVisuals.Bolt(id, god, position, velocity, life);
            SurvivalGame.Audio.Sfx.Play(god == God.Artemis ? "sfx_spell_silver_arrow" : "sfx_spell_sunbolt", position);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ImpactRpc(int id, God god, Vector3 point)
        {
            MagicVisuals.EndBolt(id, god, point);
            SurvivalGame.Audio.Sfx.Play("sfx_spell_impact", point);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BurstRpc(Vector3 point, Color color, float size)
        {
            MagicVisuals.Burst(point, color, size);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void VinesRpc(int id, Vector3 point, float radius, float seconds)
        {
            MagicVisuals.Vines(id, point, radius, seconds);
            SurvivalGame.Audio.Sfx.Play("sfx_spell_vines", point);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BurnVinesRpc(int id, Vector3 point, bool burning)
        {
            MagicVisuals.BurnVines(id, point, burning);
            if (burning)
            {
                SurvivalGame.Audio.Sfx.Play("sfx_spell_vines_burn", point);
            }
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void MarkRpc(NetworkObjectReference target, float height, float seconds)
        {
            if (_identity.IsLocalHuman && target.TryGet(out NetworkObject marked))
            {
                MagicVisuals.Mark(marked.transform, height, seconds);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void AegisRpc(float seconds)
        {
            MagicVisuals.Aegis(transform, SpellBook.Get(God.Athena).Color, seconds);
            SurvivalGame.Audio.Sfx.Play("sfx_spell_aegis", transform.position + Vector3.up);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void WarCryRpc(float seconds, float radius)
        {
            MagicVisuals.Aura(transform, SpellBook.Get(God.Ares).Color, seconds, radius);
            SurvivalGame.Audio.Sfx.Play("sfx_spell_warcry", transform.position);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void WaveRpc(Vector3 origin, Vector3 direction, float range)
        {
            MagicVisuals.Wave(origin, direction, range, SpellBook.WaveArc, SpellBook.Get(God.Poseidon).Color);
            SurvivalGame.Audio.Sfx.Play("sfx_spell_wave", origin);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void PuddleRpc(Vector3 point, float radius, float seconds)
        {
            MagicVisuals.Puddle(point, radius, seconds, SpellBook.Get(God.Poseidon).Color);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void SoakRpc(NetworkObjectReference target, float seconds)
        {
            if (target.TryGet(out NetworkObject soaked))
            {
                MagicVisuals.Soak(soaked.transform, seconds);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void RevealRpc(float seconds)
        {
            MagicVisuals.Cloud(transform, seconds);
        }
    }
}
