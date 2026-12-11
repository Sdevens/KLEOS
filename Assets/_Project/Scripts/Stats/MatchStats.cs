using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SurvivalGame.Bots;
using SurvivalGame.Combat;
using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Stats
{
    /// <summary>
    /// Host only. Watches a match and writes a stats file when it ends: winner, length, time per trial, kills and
    /// damage by weapon and spell, credits earned and spent, items bought and how each character died. The
    /// combat, credit and merchant code report into the Record... calls; <see cref="Tick"/> finds deaths.
    /// </summary>
    public static class MatchStats
    {
        private const float KillCreditSeconds = 20f;

        private struct LastHit
        {
            public PlayerIdentity Player;
            public string Name;
            public string Source;
            public float Time;
        }

        private static readonly Dictionary<HitTarget, LastHit> Hits = new Dictionary<HitTarget, LastHit>();
        private static readonly Dictionary<PlayerIdentity, PlayerRecord> Players = new Dictionary<PlayerIdentity, PlayerRecord>();
        private static readonly Dictionary<PlayerIdentity, string> Notes = new Dictionary<PlayerIdentity, string>();
        private static readonly HashSet<PlayerIdentity> Dead = new HashSet<PlayerIdentity>();

        private static MatchRecord _current;
        private static float _startTime;
        private static TrialPhase _phase = TrialPhase.Inactive;
        private static float _phaseStart;
        private static int _deaths;
        private static int _contestants;

        /// <summary>Raised on the host when a match's file has been written.</summary>
        public static event Action<MatchRecord> Completed;

        /// <summary>
        /// Host only: a contestant died. Victim, the player or bot who dealt the killing hit (null for a mob, the ring or
        /// the gods), who killed them in words, and with what. Raised once per death, during a round.
        /// </summary>
        public static event Action<PlayerIdentity, PlayerIdentity, string, string> PlayerDied;

        public static bool IsActive => _current != null;

        /// <summary>Where the files go.</summary>
        public static string Folder => Path.Combine(Application.persistentDataPath, "MatchStats");

        public static string LastFile { get; private set; } = string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Hits.Clear();
            Players.Clear();
            Notes.Clear();
            Dead.Clear();
            _current = null;
            Completed = null;
        }

        // ---------- Start and end ----------

        public static void Begin(IEnumerable<PlayerIdentity> contestants, bool solo, BotDifficulty difficulty, float timerScale)
        {
            Hits.Clear();
            Players.Clear();
            Notes.Clear();
            Dead.Clear();
            _deaths = 0;
            _phase = TrialPhase.Inactive;
            _startTime = Time.time;

            _current = new MatchRecord
            {
                StartedUtc = DateTime.UtcNow.ToString("o"),
                Solo = solo,
                BotDifficulty = difficulty.ToString(),
                Sections = MapSections.Count,
                TimerScale = timerScale,
            };

            foreach (PlayerIdentity player in contestants)
            {
                Players[player] = new PlayerRecord { Name = player.DisplayName, IsBot = player.IsBot };
                if (player.IsBot)
                {
                    _current.Bots++;
                }
                else
                {
                    _current.Humans++;
                }
            }

            _contestants = Players.Count;
        }

        /// <summary>The match is over: finish the numbers, write the file and return the record.</summary>
        public static MatchRecord End(PlayerIdentity winner, bool bossDefeated, int trialReached)
        {
            if (_current == null)
            {
                return null;
            }

            Tick();
            ClosePhase();

            MatchRecord record = _current;
            _current = null;
            record.DurationSeconds = Time.time - _startTime;
            record.BossDefeated = bossDefeated;
            record.Winner = winner != null ? winner.DisplayName : string.Empty;
            record.WinnerIsBot = winner != null && winner.IsBot;

            foreach (KeyValuePair<PlayerIdentity, PlayerRecord> pair in Players)
            {
                PlayerRecord player = pair.Value;
                if (pair.Key != null && pair.Key == winner)
                {
                    player.Placement = 1;
                    player.Survived = true;
                }
                else if (pair.Key != null && !Dead.Contains(pair.Key) && !pair.Key.Parts.Health.IsDead)
                {
                    // Alive but not the winner (a solo run ended by the clock, say): counts as surviving.
                    player.Survived = true;
                    player.Placement = 1;
                }

                player.TrialReached = Mathf.Max(player.TrialReached, 1);
                record.Players.Add(player);
            }

            record.Players.Sort((a, b) => a.Placement != b.Placement ? a.Placement.CompareTo(b.Placement) :
                string.CompareOrdinal(a.Name, b.Name));
            Write(record);
            Completed?.Invoke(record);
            Players.Clear();
            Hits.Clear();
            return record;
        }

        private static void Write(MatchRecord record)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string name = "match_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".json";
                LastFile = Path.Combine(Folder, name);
                File.WriteAllText(LastFile, JsonUtility.ToJson(record, true));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Could not save the match stats: " + exception.Message);
            }
        }

        // ---------- Reports from the game ----------

        /// <summary>A player's weapon or spell hurt something.</summary>
        public static void RecordDamage(PlayerIdentity attacker, HitTarget victim, float dealt, string source)
        {
            if (_current == null || attacker == null || victim == null || dealt <= 0f)
            {
                return;
            }

            MatchRecord.Add(_current.DamageBySource, source, dealt);
            if (Players.TryGetValue(attacker, out PlayerRecord record))
            {
                record.DamageDealt += dealt;
            }

            Remember(victim, new LastHit { Player = attacker, Name = attacker.DisplayName, Source = source, Time = Time.time });
            AddTaken(victim, dealt);
        }

        /// <summary>A mob hurt someone.</summary>
        public static void RecordMobDamage(GameObject mob, HitTarget victim, float dealt)
        {
            if (_current == null || mob == null || victim == null || dealt <= 0f)
            {
                return;
            }

            string name = MobName(mob);
            MatchRecord.Add(_current.DamageBySource, name, dealt);
            Remember(victim, new LastHit { Player = null, Name = name, Source = string.Empty, Time = Time.time });
            AddTaken(victim, dealt);
        }

        public static void RecordEarned(PlayerIdentity player, int amount)
        {
            if (_current == null || player == null || amount <= 0)
            {
                return;
            }

            _current.CreditsEarned += amount;
            if (Players.TryGetValue(player, out PlayerRecord record))
            {
                record.CreditsEarned += amount;
            }
        }

        public static void RecordPurchase(PlayerIdentity player, string item, int amount, int price)
        {
            if (_current == null || player == null)
            {
                return;
            }

            _current.CreditsSpent += price;
            MatchRecord.Add(_current.ItemsBought, item, amount);
            if (Players.TryGetValue(player, out PlayerRecord record))
            {
                record.CreditsSpent += price;
                MatchRecord.Add(record.ItemsBought, item, amount);
            }
        }

        /// <summary>The cause of the next death of this player, for deaths nobody dealt (the divine fire).</summary>
        public static void NoteCause(PlayerIdentity player, string cause)
        {
            if (player != null)
            {
                Notes[player] = cause;
            }
        }

        private static void Remember(HitTarget victim, LastHit hit)
        {
            Hits[victim] = hit;
        }

        private static void AddTaken(HitTarget victim, float dealt)
        {
            if (victim is PlayerHitTarget)
            {
                PlayerIdentity identity = victim.GetComponent<PlayerIdentity>();
                if (identity != null && Players.TryGetValue(identity, out PlayerRecord record))
                {
                    record.DamageTaken += dealt;
                }
            }
        }

        public static string MobName(GameObject mob)
        {
            string name = mob.name;
            int clone = name.IndexOf("(Clone)", StringComparison.Ordinal);
            return clone > 0 ? name.Substring(0, clone).Trim() : name;
        }

        // ---------- Watching ----------

        /// <summary>Host only, every frame of a round: trial times, deaths and kills.</summary>
        public static void Tick()
        {
            if (_current == null)
            {
                return;
            }

            TrackPhase();
            FindPlayerDeaths();
            FindMobDeaths();
        }

        private static void TrackPhase()
        {
            TrialManager trials = TrialManager.Instance;
            if (trials == null || trials.Phase == _phase)
            {
                return;
            }

            ClosePhase();
            _phase = trials.Phase;
            _phaseStart = Time.time;
        }

        private static void ClosePhase()
        {
            int index = _phase == TrialPhase.Trial1 ? 0 : _phase == TrialPhase.Trial2 ? 1 : _phase == TrialPhase.Trial3 ? 2 : -1;
            if (index >= 0 && _current != null)
            {
                _current.TrialSeconds[index] += Time.time - _phaseStart;
            }

            _phase = TrialPhase.Inactive;
        }

        private static int TrialNumber()
        {
            switch (_phase)
            {
                case TrialPhase.Trial1:
                case TrialPhase.Window1:
                case TrialPhase.Transit1:
                    return 1;
                case TrialPhase.Trial2:
                case TrialPhase.Window2:
                case TrialPhase.Transit2:
                case TrialPhase.Countdown2:
                    return 2;
                default:
                    return 3;
            }
        }

        private static void FindPlayerDeaths()
        {
            List<PlayerIdentity> fresh = null;
            foreach (KeyValuePair<PlayerIdentity, PlayerRecord> pair in Players)
            {
                PlayerIdentity player = pair.Key;
                if (player == null || Dead.Contains(player))
                {
                    continue;
                }

                if (player.Parts != null && player.Parts.Health.IsDead)
                {
                    if (fresh == null)
                    {
                        fresh = new List<PlayerIdentity>();
                    }

                    fresh.Add(player);
                }
                else
                {
                    pair.Value.TrialReached = Mathf.Max(pair.Value.TrialReached, TrialNumber());
                }
            }

            if (fresh == null)
            {
                return;
            }

            foreach (PlayerIdentity victim in fresh)
            {
                RecordDeath(victim);
            }
        }

        private static void RecordDeath(PlayerIdentity victim)
        {
            Dead.Add(victim);
            PlayerRecord record = Players[victim];
            record.Placement = Mathf.Max(_contestants > 1 ? 2 : 1, _contestants - _deaths);
            _deaths++;
            record.DiedAtSeconds = Time.time - _startTime;
            record.DiedInTrial = TrialNumber();
            record.TrialReached = Mathf.Max(record.TrialReached, record.DiedInTrial);

            HitTarget target = victim.GetComponent<PlayerHitTarget>();
            string killer = string.Empty;
            string source = string.Empty;
            PlayerIdentity killerPlayer = null;
            if (target != null && Hits.TryGetValue(target, out LastHit hit) && Time.time - hit.Time <= KillCreditSeconds)
            {
                killer = hit.Name;
                killerPlayer = hit.Player;
                source = hit.Source;
                if (hit.Player != null && Players.TryGetValue(hit.Player, out PlayerRecord attacker))
                {
                    attacker.PlayerKills++;
                    MatchRecord.Add(_current.KillsBySource, source, 1f);
                }
                else
                {
                    MatchRecord.Add(_current.KillsBySource, killer, 1f);
                }
            }
            else if (Notes.TryGetValue(victim, out string note))
            {
                killer = note;
            }
            else
            {
                killer = "the gods";
            }

            record.KilledBy = killer;
            record.KilledWith = source;
            if (target != null)
            {
                Hits.Remove(target);
            }

            MatchManager match = MatchManager.Instance;
            if (match != null && match.IsSpawned)
            {
                match.ServerAnnounceDeath(victim.NetworkObjectId, killer, source);
            }

            PlayerDied?.Invoke(victim, killerPlayer, killer, source);
        }

        private static void FindMobDeaths()
        {
            if (Hits.Count == 0)
            {
                return;
            }

            List<HitTarget> done = null;
            foreach (KeyValuePair<HitTarget, LastHit> pair in Hits)
            {
                HitTarget victim = pair.Key;
                bool gone = victim == null;
                if (!gone && victim is PlayerHitTarget)
                {
                    continue;
                }

                bool dead = !gone && victim.Health != null && victim.Health.IsDead;
                bool stale = Time.time - pair.Value.Time > KillCreditSeconds;
                if (!gone && !dead && !stale)
                {
                    continue;
                }

                if (done == null)
                {
                    done = new List<HitTarget>();
                }

                done.Add(victim);
                if (dead && pair.Value.Player != null && Players.TryGetValue(pair.Value.Player, out PlayerRecord attacker))
                {
                    attacker.MobKills++;
                    _current.MobKills++;
                    MatchRecord.Add(_current.MobKillsBySource, pair.Value.Source, 1f);
                }
            }

            if (done != null)
            {
                foreach (HitTarget victim in done)
                {
                    Hits.Remove(victim);
                }
            }
        }

        // ---------- What the clients are told ----------

        /// <summary>The end-of-match table, as one string the host sends to everyone.</summary>
        public static string Pack(MatchRecord record, int runTrial)
        {
            StringBuilder text = new StringBuilder();
            text.Append(record.Winner).Append('|').Append(Mathf.RoundToInt(record.DurationSeconds)).Append('|')
                .Append(record.Solo ? 1 : 0).Append('|').Append(record.BossDefeated ? 1 : 0).Append('|')
                .Append(record.MobKills).Append('|').Append(runTrial);
            foreach (PlayerRecord player in record.Players)
            {
                text.Append('\n').Append(player.Name).Append('|').Append(player.IsBot ? 1 : 0).Append('|')
                    .Append(player.Placement).Append('|').Append(player.PlayerKills).Append('|').Append(player.MobKills).Append('|')
                    .Append(Mathf.RoundToInt(player.DamageDealt)).Append('|').Append(player.CreditsEarned).Append('|')
                    .Append(player.TrialReached).Append('|').Append(player.Survived ? 1 : 0).Append('|')
                    .Append(player.KilledBy).Append('|').Append(player.KilledWith).Append('|')
                    .Append(Mathf.RoundToInt(player.DamageTaken));
            }

            return text.ToString();
        }
    }
}
