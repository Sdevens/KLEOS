using System.Collections.Generic;
using SurvivalGame.Combat;
using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using SurvivalGame.UI;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Runs the god challenges (<see cref="GodChallenge"/>): opens the Common ones in Trial 1 and the Rare and Unique
    /// ones in Trial 2, keeps each one's shared state, gives the sigil when one is won (it rises from the altar in
    /// light) and sends that challenge's signal to everyone (a toast with the direction, and a sight or sound across
    /// the island, so finishing one is risky). Each challenge can be won once per match.
    /// Lives on the Match object in TestMap. The host decides; every computer draws.
    /// </summary>
    public class ChallengeManager : NetworkBehaviour
    {
        [Tooltip("Seconds between the sigil rising and it landing on the altar for the taking.")]
        [SerializeField, Min(0f)] private float _revealSeconds = 2.4f;
        [Tooltip("How close you must come before the challenge's hint is shown.")]
        [SerializeField, Min(1f)] private float _hintDistance = 28f;

        private struct Pending
        {
            public float At;
            public int Index;
        }

        private readonly List<GodChallenge> _challenges = new List<GodChallenge>();
        private readonly List<Pending> _pending = new List<Pending>();
        private readonly HashSet<int> _forced = new HashSet<int>();
        private readonly Dictionary<int, GameObject> _carried = new Dictionary<int, GameObject>();
        private readonly HashSet<int> _hinted = new HashSet<int>();
        private NetworkList<ChallengeSync> _states;
        private int _trial = -1;

        public static ChallengeManager Instance { get; private set; }

        public IReadOnlyList<GodChallenge> Challenges => _challenges;

        private void Awake()
        {
            Instance = this;
            _states = new NetworkList<ChallengeSync>();
            Add(new ForgeChallenge());
            Add(new OrchardChallenge());
            Add(new MirrorChallenge());
            Add(new StagChallenge());
            Add(new MessengerChallenge());
            Add(new OwlChallenge());
            Add(new DuelChallenge());
            Add(new StormChallenge());
            Add(new FountainChallenge());
            Add(new CatacombChallenge());
        }

        private void Add(GodChallenge challenge)
        {
            challenge.Attach(this, _challenges.Count);
            _challenges.Add(challenge);
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                _states.Clear();
                for (int i = 0; i < _challenges.Count; i++)
                {
                    _states.Add(new ChallengeSync());
                }
            }
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            base.OnDestroy();
        }

        public ChallengeSync Get(int index)
        {
            return _states != null && index >= 0 && index < _states.Count ? _states[index] : default;
        }

        public GodChallenge Find(God god)
        {
            foreach (GodChallenge challenge in _challenges)
            {
                if (challenge.God == god)
                {
                    return challenge;
                }
            }

            return null;
        }

        /// <summary>
        /// True when a point is within `radius` of any challenge's place (its middle, and its extra spots such as the
        /// owl's perch). Used to keep loose sigils and the owl from landing on top of another challenge.
        /// </summary>
        public static bool IsNearChallenge(Vector3 point, float radius, GodChallenge except = null)
        {
            ChallengeManager manager = Instance;
            if (manager == null)
            {
                return false;
            }

            float r2 = radius * radius;
            foreach (GodChallenge challenge in manager._challenges)
            {
                if (challenge == except || !challenge.IsBuilt)
                {
                    continue;
                }

                foreach (Vector3 spot in challenge.KeepClearPoints())
                {
                    Vector3 d = spot - point;
                    d.y = 0f;
                    if (d.sqrMagnitude < r2)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Host only.</summary>
        public void ServerWrite(int index, ChallengeSync s)
        {
            // A use that won the challenge has already marked it won; never undo that.
            if (IsServer && index >= 0 && index < _states.Count && _states[index].State != ChallengeStatus.Won)
            {
                _states[index] = s;
            }
        }

        // ---------- Every frame ----------

        private void Update()
        {
            if (!IsSpawned || _states.Count != _challenges.Count)
            {
                return;
            }

            if (IsServer)
            {
                ServerFrame();
            }

            for (int i = 0; i < _challenges.Count; i++)
            {
                _challenges[i].Frame();
                DrawCarried(i);
            }

            LocalHints();
        }

        private void ServerFrame()
        {
            // A paused solo game: challenge timers (the message run, the bellows, Zeus's storm) wait.
            float paused = GamePause.PausedDelta;
            if (paused > 0f)
            {
                for (int i = 0; i < _states.Count; i++)
                {
                    ChallengeSync held = _states[i];
                    if (held.Until > 0.0 && held.State != ChallengeStatus.Won)
                    {
                        held.Until += paused;
                        _states[i] = held;
                    }
                }

                return;
            }

            if (CurrentTrial() != _trial)
            {
                ServerOpenForTrial();
            }

            for (int i = 0; i < _challenges.Count; i++)
            {
                ChallengeSync s = _states[i];
                if (s.State != ChallengeStatus.Ready && s.State != ChallengeStatus.Active)
                {
                    continue;
                }

                bool changed = false;
                if (s.Holder != 0)
                {
                    PlayerIdentity holder = FindPlayer(s.Holder);
                    Health health = holder != null ? holder.GetComponent<Health>() : null;
                    if (health == null || health.IsDead)
                    {
                        _challenges[i].OnHolderLost(ref s);
                        changed = true;
                    }
                }

                changed |= _challenges[i].ServerTick(ref s);
                if (changed && _states[i].State != ChallengeStatus.Won)
                {
                    _states[i] = s;
                }
            }

            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (Time.time >= _pending[i].At)
                {
                    GodChallenge challenge = _challenges[_pending[i].Index];
                    SigilPlacer.Give(challenge.God, challenge.RewardPoint + Vector3.up * 0.4f);
                    _pending.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Host only: opens the current trial's challenges now (built first, so their places are known). Called at a trial
        /// start before loose blessings are placed, so the owl picks its perch first and the blessings keep clear of it.
        /// </summary>
        public void ServerOpenForTrial()
        {
            if (!IsServer || _states.Count != _challenges.Count)
            {
                return;
            }

            _trial = CurrentTrial();
            for (int i = 0; i < _challenges.Count; i++)
            {
                if (_challenges[i].Trial == _trial)
                {
                    _challenges[i].BuildNow();
                }

                UpdateOpen(i);
            }
        }

        // 1 in Trial 1, 2 in Trial 2, else 0 (nothing open).
        private static int CurrentTrial()
        {
            TrialManager trials = TrialManager.Instance;
            MatchManager match = MatchManager.Instance;
            if (trials == null || match == null || match.State != MatchState.Playing)
            {
                return 0;
            }

            return trials.Phase == TrialPhase.Trial1 ? 1 : trials.Phase == TrialPhase.Trial2 ? 2 : 0;
        }

        private void UpdateOpen(int index)
        {
            ChallengeSync s = _states[index];
            if (s.State == ChallengeStatus.Won)
            {
                return;
            }

            // A challenge behind the mist walls (a closed map section) stays shut: nobody could reach it.
            GodChallenge challenge = _challenges[index];
            // Outskirts challenges are judged by their section alone (the stag's slope lies near the city wall).
            bool reachable = !challenge.IsBuilt || !MapSections.Restricted ||
                (challenge.Trial == 1 ? MapSections.IsActiveSection(MapSections.SectionOf(challenge.Center)) : MapSections.IsOpen(challenge.Center));
            bool open = _forced.Contains(index) || (_trial != 0 && challenge.Trial == _trial && reachable);
            if (open && s.State == ChallengeStatus.Dormant)
            {
                s = new ChallengeSync { Seed = Random.Range(1, int.MaxValue), State = ChallengeStatus.Ready };
                _challenges[index].OnOpen(ref s);
                _states[index] = s;
            }
            else if (!open && s.State != ChallengeStatus.Dormant)
            {
                _challenges[index].OnHolderLost(ref s);
                _challenges[index].OnClose();
                _states[index] = new ChallengeSync();
            }
        }

        // ---------- Winning ----------

        /// <summary>Host only: the challenge is won. The sigil rises from its altar, then lands; everyone gets the signal.</summary>
        public void ServerWin(int index)
        {
            if (!IsServer || index < 0 || index >= _challenges.Count || _states[index].State == ChallengeStatus.Won)
            {
                return;
            }

            GodChallenge challenge = _challenges[index];
            ChallengeSync s = _states[index];
            challenge.OnHolderLost(ref s);
            s.State = ChallengeStatus.Won;
            s.Holder = 0;
            s.Until = 0.0;
            _states[index] = s;
            challenge.OnClose();
            _forced.Remove(index);
            _pending.Add(new Pending { At = Time.time + _revealSeconds, Index = index });
            WonRpc(index, challenge.IsBuilt ? challenge.RewardPoint : Vector3.zero);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void WonRpc(int index, Vector3 reward)
        {
            GodChallenge challenge = _challenges[index];
            SpellBook.Spell spell = SpellBook.Get(challenge.God);
            if (reward != Vector3.zero)
            {
                MagicVisuals.RisingSigil(reward, spell.Color, _revealSeconds + 0.6f);
                SurvivalGame.World.SynthSounds.PlayAt(SurvivalGame.World.SynthSounds.Chime, reward, 1f);
            }

            challenge.PlaySignal(reward != Vector3.zero ? reward : challenge.Center);
            string where = challenge.IsBuilt ? $" (in the {ChallengeKit.Compass(reward != Vector3.zero ? reward : challenge.Center)} of the island)" : string.Empty;
            HudMessages.Notify($"{challenge.SignalText}{where}", HudTone.Gold);
            if (challenge.IsBuilt)
            {
                // The signal shows on the map and the compass for two minutes.
                MapMarkers.Remove(GoalKey(index));
                MapMarkers.Set("signal:" + index, reward != Vector3.zero ? reward : challenge.Center,
                    challenge.God + " sigil won", spell.Color, 120f);
            }
        }

        /// <summary>Host only: a one-off effect of a challenge, shown on every computer (a splash, a strike...).</summary>
        public void ServerEffect(int index, int kind, Vector3 point)
        {
            if (IsServer)
            {
                EffectRpc(index, kind, point);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void EffectRpc(int index, int kind, Vector3 point)
        {
            if (index >= 0 && index < _challenges.Count)
            {
                _challenges[index].PlayEffect(kind, point);
            }
        }

        /// <summary>The holder's computer: send continuous input to the host (a few times a second at most).</summary>
        public void SendInput(int index, Vector4 value)
        {
            if (IsSpawned)
            {
                InputRpc(index, value);
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void InputRpc(int index, Vector4 value, RpcParams rpcParams = default)
        {
            if (index < 0 || index >= _challenges.Count ||
                !NetworkManager.ConnectedClients.TryGetValue(rpcParams.Receive.SenderClientId, out NetworkClient client) ||
                client.PlayerObject == null)
            {
                return;
            }

            ChallengeSync s = _states[index];
            PlayerIdentity player = client.PlayerObject.GetComponent<PlayerIdentity>();
            if (player == null || s.Holder != player.NetworkObjectId)
            {
                return;
            }

            if (_challenges[index].ServerInput(player, value, ref s))
            {
                ServerWrite(index, s);
            }
        }

        /// <summary>True while this player's hands are busy with a challenge (see <see cref="GodChallenge.LocksHands"/>).</summary>
        public bool HandsBusy(ulong playerObjectId)
        {
            if (!IsSpawned || playerObjectId == 0 || _states.Count != _challenges.Count)
            {
                return false;
            }

            for (int i = 0; i < _challenges.Count; i++)
            {
                ChallengeSync s = _states[i];
                if (s.Holder == playerObjectId && _challenges[i].LocksHands(s))
                {
                    return true;
                }
            }

            return false;
        }

        // ---------- Messages ----------

        /// <summary>
        /// Host only: a short line for one player (ignored for bots). With a challenge index it also becomes that
        /// challenge's next step in the player's journal, so it stays readable after the toast fades.
        /// </summary>
        public void ServerTell(PlayerIdentity player, string text, int challenge = -1)
        {
            if (IsServer && player != null && !player.IsBot)
            {
                TellRpc(player.NetworkObjectId, text, challenge);
            }
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void TellRpc(ulong playerObject, string text, int challenge)
        {
            PlayerIdentity local = LocalPlayer();
            if (local == null || local.NetworkObjectId != playerObject)
            {
                return;
            }

            HudMessages.Notify(text, HudTone.Calm);
            if (challenge >= 0 && challenge < _challenges.Count)
            {
                _hinted.Add(challenge);
                HudJournal.SetObjective(GoalKey(challenge), _challenges[challenge].Title, text);
                MarkFound(challenge);
            }
        }

        private static string GoalKey(int index)
        {
            return "challenge:" + index;
        }

        /// <summary>
        /// This computer: the Fates just spoke a challenge's hint (god named in lower case). The open challenge of that
        /// god becomes a goal (its own hint, plus what Lachesis said), so the hint is never only spoken. It is kept and
        /// removed like the goal you get by coming near.
        /// </summary>
        public void LocalHintGoal(string god, string spoken)
        {
            for (int i = 0; i < _challenges.Count; i++)
            {
                GodChallenge challenge = _challenges[i];
                ChallengeSync s = _states[i];
                bool open = s.State == ChallengeStatus.Ready || s.State == ChallengeStatus.Active;
                if (!open || !string.Equals(challenge.God.ToString(), god, System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string key = GoalKey(i);
                if (!HudJournal.Has(key))
                {
                    HudJournal.SetObjective(key, challenge.Title, $"Lachesis: \"{spoken}\" {Capitalize(challenge.Hint)}");
                }
            }
        }

        /// <summary>True when this god's challenge has been won in the current match.</summary>
        public bool IsWon(God god)
        {
            for (int i = 0; i < _challenges.Count; i++)
            {
                if (_challenges[i].God == god && Get(i).State == ChallengeStatus.Won)
                {
                    return true;
                }
            }

            return false;
        }

        private static PlayerIdentity LocalPlayer()
        {
            NetworkManager network = NetworkManager.Singleton;
            NetworkObject mine = network != null && network.LocalClient != null ? network.LocalClient.PlayerObject : null;
            return mine != null ? mine.GetComponent<PlayerIdentity>() : null;
        }

        private static PlayerIdentity FindPlayer(ulong objectId)
        {
            NetworkManager network = NetworkManager.Singleton;
            return network != null && network.SpawnManager != null &&
                network.SpawnManager.SpawnedObjects.TryGetValue(objectId, out NetworkObject found)
                ? found.GetComponent<PlayerIdentity>() : null;
        }

        // The first time you come near an open challenge (that can be done now) you get its hint, and it becomes a
        // goal in your journal: kept on screen in the goals tracker with its timer, until it is won or closes. Nothing
        // here uses the big banner, so a challenge's words never cover the middle of the screen.
        private void LocalHints()
        {
            PlayerIdentity local = LocalPlayer();
            for (int i = 0; i < _challenges.Count; i++)
            {
                GodChallenge challenge = _challenges[i];
                ChallengeSync s = _states[i];
                string key = GoalKey(i);
                bool open = s.State == ChallengeStatus.Ready || s.State == ChallengeStatus.Active;
                if (!open)
                {
                    MapMarkers.Remove(key);
                    if (HudJournal.Has(key))
                    {
                        HudJournal.Complete(key, s.State == ChallengeStatus.Won
                            ? $"{challenge.Title}: the sigil has been won." : $"{challenge.Title}: closed for this trial.");
                    }

                    continue;
                }

                if (local == null || !challenge.IsBuilt)
                {
                    continue;
                }

                if (challenge.AvailableNow && !_hinted.Contains(i) &&
                    (local.transform.position - challenge.Center).sqrMagnitude < _hintDistance * _hintDistance)
                {
                    _hinted.Add(i);
                    HudMessages.Notify($"{challenge.Title}: {challenge.Hint}", HudTone.Gold);
                    HudJournal.SetObjective(key, challenge.Title, Capitalize(challenge.Hint));
                    MarkFound(i);
                }

                if (HudJournal.Has(key))
                {
                    HudJournal.SetNote(key, challenge.AvailableNow ? string.Empty : "Can be done " + challenge.WaitText + ".");
                    HudJournal.SetTimer(key, s.Holder == local.NetworkObjectId ? challenge.TimerLabel(s) : string.Empty);
                }
            }
        }

        // A challenge you found stays marked on the map and the compass until it is over.
        private void MarkFound(int index)
        {
            GodChallenge challenge = _challenges[index];
            if (challenge.IsBuilt)
            {
                MapMarkers.Set(GoalKey(index), challenge.Center, challenge.Title, SpellBook.Get(challenge.God).Color);
            }
        }

        private static string Capitalize(string text)
        {
            return string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        // Whatever a holder carries floats over their head, for everyone to see.
        private void DrawCarried(int index)
        {
            ChallengeSync s = _states[index];
            PlayerIdentity holder = s.Holder != 0 ? FindPlayer(s.Holder) : null;
            bool shows = holder != null && _challenges[index].ShowsCarried(s, out Color color);
            _carried.TryGetValue(index, out GameObject shown);
            if (!shows)
            {
                if (shown != null)
                {
                    Destroy(shown);
                    _carried.Remove(index);
                }

                return;
            }

            _challenges[index].ShowsCarried(s, out color);
            if (shown == null)
            {
                shown = SurvivalGame.World.Primitives.Create(PrimitiveType.Sphere);
                Destroy(shown.GetComponent<Collider>());
                shown.name = "Carried " + _challenges[index].God;
                shown.transform.localScale = Vector3.one * 0.45f;
                shown.GetComponent<Renderer>().sharedMaterial = ChallengeKit.SolidMaterial(color, 2.5f);
                ChallengeKit.Glow(shown.transform, shown.transform.position, color, 5f, 2f).transform.localPosition = Vector3.zero;
                _carried[index] = shown;
            }

            shown.transform.position = holder.transform.position + Vector3.up * (2.35f + 0.08f * Mathf.Sin(Time.time * 4f));
        }

        // ---------- Rounds and the developer panel (host) ----------

        /// <summary>Host only: a new round: every challenge closes and can be won again.</summary>
        public static void ServerResetAll()
        {
            ChallengeManager manager = Instance;
            if (manager == null || !manager.IsServer || !manager.IsSpawned)
            {
                return;
            }

            manager._forced.Clear();
            manager._pending.Clear();
            manager._trial = -1;
            for (int i = 0; i < manager._challenges.Count; i++)
            {
                ChallengeSync s = manager._states[i];
                if (s.State != ChallengeStatus.Dormant)
                {
                    manager._challenges[i].OnHolderLost(ref s);
                    manager._challenges[i].OnClose();
                }

                manager._states[i] = new ChallengeSync();
            }

            manager.ResetLocalRpc();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void ResetLocalRpc()
        {
            _hinted.Clear();
            HudJournal.ClearObjectives("challenge:");
            MapMarkers.Clear("challenge:");
            MapMarkers.Clear("signal:");
            SignalEffects.ClearAll();
        }

        /// <summary>Host only: opens a challenge now, whatever the trial (it stays open until won or a new round).</summary>
        public void DevOpen(God god)
        {
            GodChallenge challenge = Find(god);
            if (!IsServer || challenge == null)
            {
                return;
            }

            if (_states[challenge.Index].State == ChallengeStatus.Won)
            {
                _states[challenge.Index] = new ChallengeSync();
            }

            _forced.Add(challenge.Index);
            UpdateOpen(challenge.Index);
        }

        /// <summary>Host only: wins a challenge now (opening it first if needed).</summary>
        public void DevComplete(God god)
        {
            GodChallenge challenge = Find(god);
            if (!IsServer || challenge == null)
            {
                return;
            }

            if (_states[challenge.Index].State == ChallengeStatus.Dormant)
            {
                DevOpen(god);
            }

            challenge.DevComplete();
        }
    }
}
