using SurvivalGame.Combat;
using SurvivalGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// One god's challenge: a short task at a special place that earns that god's sigil, once per match. Every
    /// computer builds the same props when the place's scene is loaded and draws them from the shared
    /// <see cref="ChallengeSync"/>; the host runs the rules (<see cref="ServerUse"/>, <see cref="ServerTick"/>) and
    /// <see cref="ChallengeManager"/> handles the rest: when it is open, the reward rising from the altar, the signal
    /// sent across the island, and things people carry. To add one: subclass this and add it to the manager's list.
    /// </summary>
    public abstract class GodChallenge
    {
        private Transform _anchor;
        private Transform _holder;
        private float _nextLook;

        public ChallengeManager Manager { get; private set; }
        public int Index { get; private set; }

        public abstract God God { get; }

        /// <summary>1: open in Trial 1 (the Outskirts), 2: in Trial 2 (the City).</summary>
        public abstract int Trial { get; }

        /// <summary>The challenge's name, e.g. "The Forge of Kaminos".</summary>
        public abstract string Title { get; }

        /// <summary>One line on what to do, shown when you come near.</summary>
        public abstract string Hint { get; }

        /// <summary>What everyone is told when it is won (the signal), without the direction.</summary>
        public abstract string SignalText { get; }

        /// <summary>
        /// False while the challenge can't be done at all (the stag only at night, the mirrors only by day, Zeus only in a
        /// storm). Its hint is not shown then, so nobody is told about a challenge they can't start.
        /// </summary>
        public virtual bool AvailableNow => true;

        /// <summary>When it can be done, for the journal while it is not available ("only at night").</summary>
        public virtual string WaitText => string.Empty;

        /// <summary>Simple enough for bots to try sometimes.</summary>
        public virtual bool BotFriendly => false;

        /// <summary>The props are built (the place's scene is loaded on this computer).</summary>
        public bool IsBuilt => _holder != null;

        /// <summary>Where the place is (for hints, bots and the dev panel). Only valid when built.</summary>
        public Vector3 Center => _anchor != null ? AnchorPoint(_anchor) : Vector3.zero;

        /// <summary>Where the sigil rises when it is won. Only valid when built.</summary>
        public abstract Vector3 RewardPoint { get; }

        /// <summary>
        /// Places nothing else should be put on (loose sigils, the owl): the middle by default. Only valid when built.
        /// </summary>
        public virtual System.Collections.Generic.IEnumerable<Vector3> KeepClearPoints()
        {
            yield return Center;
        }

        /// <summary>Where the dev panel puts you to try it.</summary>
        public virtual Vector3 DevSpot => Center;

        public ChallengeSync State => Manager.Get(Index);

        protected double Now => NetworkManager.Singleton != null ? NetworkManager.Singleton.ServerTime.Time : 0.0;

        protected bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        public void Attach(ChallengeManager manager, int index)
        {
            Manager = manager;
            Index = index;
        }

        // ---------- Building (every computer) ----------

        /// <summary>The scene object the props hang under (so they go when the scene unloads), or null if not loaded.</summary>
        protected abstract Transform FindAnchor();

        /// <summary>Where the place's middle is, given its anchor.</summary>
        protected virtual Vector3 AnchorPoint(Transform anchor)
        {
            return anchor.position;
        }

        /// <summary>Builds the props under `holder` (world scale 1).</summary>
        protected abstract void Build(Transform holder, Transform anchor);

        /// <summary>Builds the props now if the place is loaded (no waiting for the next look). True when built.</summary>
        public bool BuildNow()
        {
            _nextLook = 0f;
            if (_holder == null)
            {
                _anchor = FindAnchor();
                if (_anchor != null)
                {
                    _holder = ChallengeKit.Holder(_anchor, "Challenge: " + God);
                    Build(_holder, _anchor);
                }
            }

            return _holder != null;
        }

        /// <summary>Every frame, on every computer: build when the place appears, then draw it.</summary>
        public void Frame()
        {
            if (_holder == null)
            {
                if (Time.time < _nextLook)
                {
                    return;
                }

                _nextLook = Time.time + 1f;
                _anchor = FindAnchor();
                if (_anchor == null)
                {
                    return;
                }

                _holder = ChallengeKit.Holder(_anchor, "Challenge: " + God);
                Build(_holder, _anchor);
            }

            Draw(State);
        }

        /// <summary>Every frame on every computer while built: make the props match the shared state.</summary>
        protected virtual void Draw(ChallengeSync s)
        {
        }

        // ---------- Using props (prompts on every computer, rules on the host) ----------

        /// <summary>Whether E does anything with this prop now.</summary>
        public virtual bool CanUse(int prop)
        {
            ChallengeStatus state = State.State;
            return state == ChallengeStatus.Ready || state == ChallengeStatus.Active;
        }

        public virtual bool IsAvailableTo(int prop, PlayerIdentity player)
        {
            return true;
        }

        public abstract string Prompt(int prop, PlayerIdentity player);

        public virtual string Details(int prop, PlayerIdentity player)
        {
            return Title;
        }

        /// <summary>Host only: someone pressed E on a prop.</summary>
        public void ServerUse(int prop, PlayerIdentity player)
        {
            if (player == null || !CanUse(prop) || player.GetComponent<Health>().IsDead)
            {
                return;
            }

            ChallengeSync s = State;
            if (OnUse(prop, player, ref s))
            {
                Manager.ServerWrite(Index, s);
            }
        }

        /// <summary>Host only: what using a prop does. Return true if the state changed.</summary>
        protected abstract bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s);

        /// <summary>
        /// Host only: the holder's computer sent continuous input (a mirror being turned). Return true if the state
        /// changed. The manager has already checked the sender is the holder.
        /// </summary>
        public virtual bool ServerInput(PlayerIdentity player, Vector4 value, ref ChallengeSync s)
        {
            return false;
        }

        /// <summary>
        /// True while the holder's hands are busy with this challenge (no attacks, blocks, dodges, spells or walking).
        /// </summary>
        public virtual bool LocksHands(ChallengeSync s)
        {
            return false;
        }

        /// <summary>Host only, every frame while open. Return true if the state changed.</summary>
        public virtual bool ServerTick(ref ChallengeSync s)
        {
            return false;
        }

        /// <summary>Host only: it opens (a new trial). Set up anything random here (the seed is already set).</summary>
        public virtual void OnOpen(ref ChallengeSync s)
        {
        }

        /// <summary>Host only: whoever held the item died, left or the challenge closed. Put things back.</summary>
        public virtual void OnHolderLost(ref ChallengeSync s)
        {
            s.Holder = 0;
            s.Until = 0.0;
            if (s.State == ChallengeStatus.Active)
            {
                s.State = ChallengeStatus.Ready;
            }
        }

        /// <summary>Host only: closed (no longer this trial, or a new round). Undo anything spawned.</summary>
        public virtual void OnClose()
        {
        }

        /// <summary>The holder carries something everyone should see over their head.</summary>
        public virtual bool ShowsCarried(ChallengeSync s, out Color color)
        {
            color = Color.white;
            return false;
        }

        /// <summary>A line for a running timer of the local holder ("Message: 12 s"), or empty.</summary>
        public virtual string TimerLabel(ChallengeSync s)
        {
            return string.Empty;
        }

        /// <summary>Every computer: the signal when it is won (smoke, a beam of light, a sound...).</summary>
        public abstract void PlaySignal(Vector3 reward);

        /// <summary>Every computer: a one-off effect the host asked for (<see cref="ChallengeManager.ServerEffect"/>).</summary>
        public virtual void PlayEffect(int kind, Vector3 point)
        {
        }

        /// <summary>Host only: the dev panel's "complete now" (default: win at once).</summary>
        public virtual void DevComplete()
        {
            Manager.ServerWin(Index);
        }

        // ---------- Bots ----------

        /// <summary>
        /// Host only: what a bot doing this challenge should do next: walk to a point and, once close, press E on the
        /// prop (null: only walk). False when there is nothing to do.
        /// </summary>
        public virtual bool TryBotStep(PlayerIdentity bot, out Vector3 walkTo, out ChallengeProp use)
        {
            walkTo = Vector3.zero;
            use = null;
            return false;
        }

        // ---------- Helpers ----------

        protected static PlayerIdentity Find(ulong objectId)
        {
            NetworkManager network = NetworkManager.Singleton;
            if (objectId == 0 || network == null || network.SpawnManager == null ||
                !network.SpawnManager.SpawnedObjects.TryGetValue(objectId, out NetworkObject found))
            {
                return null;
            }

            return found.GetComponent<PlayerIdentity>();
        }

        protected static bool IsHolder(ChallengeSync s, PlayerIdentity player)
        {
            return player != null && s.Holder != 0 && s.Holder == player.NetworkObjectId;
        }

        protected static bool Near(PlayerIdentity player, Vector3 point, float distance)
        {
            return player != null && (player.transform.position - point).sqrMagnitude <= distance * distance;
        }

        protected void Tell(PlayerIdentity player, string text)
        {
            Manager.ServerTell(player, text, Index);
        }
    }
}
