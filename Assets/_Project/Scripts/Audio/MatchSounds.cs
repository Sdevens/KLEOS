using SurvivalGame.AI;
using SurvivalGame.Combat;
using SurvivalGame.Economy;
using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// The match's own sounds on this computer (on the Game Audio object), read from the shared state so they need no
    /// extra network messages: the last three seconds of every countdown tick, a gong when a trial starts, the horn
    /// when the gates open, a death knell where anyone falls, victory or defeat at the end, coins when your credits
    /// rise and a soft chime when you are healed.
    /// </summary>
    public class MatchSounds : MonoBehaviour
    {
        private TrialPhase _phase;
        private MatchState _state;
        private int _lastTick = -1;
        private int _credits = -1;
        private float _health = -1f;
        private PlayerIdentity _local;
        private Health _localHealth;
        private float _nextLookup;
        private BossAction _bossAction;
        private float _nextBossStep;

        private void OnEnable()
        {
            MatchManager.DeathShown += HandleDeath;
        }

        private void OnDisable()
        {
            MatchManager.DeathShown -= HandleDeath;
        }

        private void Update()
        {
            MatchManager match = MatchManager.Instance;
            TrialManager trials = TrialManager.Instance;
            if (match == null || !match.IsSpawned)
            {
                _lastTick = -1;
                _credits = -1;
                return;
            }

            FindLocal();
            MatchState state = match.State;
            if (state != _state)
            {
                if (state == MatchState.Playing && _state == MatchState.Countdown)
                {
                    Sfx.Play2D("sfx_trial_start");
                }
                else if (state == MatchState.Finished)
                {
                    bool won = _localHealth != null && !_localHealth.IsDead;
                    Sfx.Play2D(won ? "sfx_victory" : "sfx_defeat");
                }

                _state = state;
            }

            if (state == MatchState.Countdown)
            {
                Tick((float)(match.CountdownEndsAt - NetworkManager.Singleton.ServerTime.Time));
            }

            if (trials != null && trials.IsSpawned)
            {
                TrialPhase phase = trials.Phase;
                if (phase != _phase)
                {
                    if (phase == TrialPhase.Window1 || phase == TrialPhase.Window2)
                    {
                        Sfx.Play2D("sfx_gates_open");
                    }
                    else if ((phase == TrialPhase.Trial2 || phase == TrialPhase.Trial3) && _phase != TrialPhase.Inactive)
                    {
                        Sfx.Play2D("sfx_trial_start");
                    }

                    _phase = phase;
                }

                if (phase == TrialPhase.Countdown2 || phase == TrialPhase.Countdown3)
                {
                    Tick(trials.Remaining);
                }
            }

            Personal();
            Boss();
        }

        // The Minotaur: every computer sees its action, so its sounds follow that.
        private void Boss()
        {
            MinotaurBoss boss = MinotaurBoss.Active;
            if (boss == null)
            {
                _bossAction = BossAction.None;
                return;
            }

            BossAction action = boss.Action;
            Vector3 at = boss.transform.position + Vector3.up * 2f;
            if (action != _bossAction)
            {
                string id = action switch
                {
                    BossAction.Awaken => "sfx_minotaur_roar",
                    BossAction.Roar => "sfx_minotaur_roar",
                    BossAction.CleaveSwing => "sfx_swing_heavy",
                    BossAction.SlamSwing => "sfx_minotaur_slam",
                    BossAction.Charging => "sfx_minotaur_charge",
                    BossAction.Stunned => "sfx_minotaur_stun",
                    _ => null,
                };

                if (id != null)
                {
                    Sfx.Play(id, at, 1f, action == BossAction.CleaveSwing ? 0.7f : 1f);
                }

                _bossAction = action;
            }

            // Heavy steps while it walks or charges.
            if ((action == BossAction.None || action == BossAction.Charging) && Time.time >= _nextBossStep)
            {
                _nextBossStep = Time.time + (action == BossAction.Charging ? 0.28f : 0.6f);
                Sfx.Play("sfx_minotaur_step", boss.transform.position, 0.7f);
            }
        }

        private void Tick(float remaining)
        {
            int second = Mathf.CeilToInt(remaining);
            if (second >= 1 && second <= 3 && second != _lastTick)
            {
                Sfx.Play2D("sfx_countdown_tick", 1f, second == 1 ? 1.25f : 1f);
            }

            _lastTick = second;
        }

        private void Personal()
        {
            PlayerCredits credits = PlayerCredits.Local;
            if (credits != null)
            {
                if (_credits >= 0 && credits.Credits > _credits)
                {
                    Sfx.Play2D("sfx_credits");
                }

                _credits = credits.Credits;
            }

            if (_localHealth != null)
            {
                float now = _localHealth.Current;
                if (_health > 0f && now >= _health + 5f && !_localHealth.IsDead)
                {
                    Sfx.Play("sfx_heal", _localHealth.transform.position + Vector3.up);
                }

                _health = now;
            }
        }

        private void HandleDeath(ulong victim, string killer, string source)
        {
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.SpawnManager != null && network.SpawnManager.SpawnedObjects.TryGetValue(victim, out NetworkObject body))
            {
                Sfx.Play("sfx_player_death", body.transform.position + Vector3.up);
            }
        }

        private void FindLocal()
        {
            if ((_local != null && _localHealth != null) || Time.unscaledTime < _nextLookup)
            {
                return;
            }

            _nextLookup = Time.unscaledTime + 1f;
            foreach (PlayerIdentity identity in PlayerIdentity.All)
            {
                if (identity != null && identity.IsLocalHuman)
                {
                    _local = identity;
                    _localHealth = identity.GetComponent<Health>();
                    _health = -1f;
                    break;
                }
            }
        }
    }
}
