using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using UnityEngine;

namespace SurvivalGame.Fates
{
    /// <summary>
    /// The lines only one player hears that depend on where that player is or how they are doing, decided on their
    /// own computer (made by <see cref="FatesBootstrap"/>):
    ///   - low health: Atropos when your health drops under <see cref="LowHealthShare"/> (again only after you heal
    ///     past half, and not more than once every <see cref="LowHealthCooldown"/> seconds);
    ///   - the tunnel: Lachesis once per passage when you reach the hidden corridor while the far exits wait;
    ///   - 10 s left outside: Atropos when the gates close in 10 s and you are not in a tunnel.
    /// </summary>
    public class FatesLocalCues : MonoBehaviour
    {
        public const float LowHealthShare = 0.25f;
        public const float LowHealthCooldown = 45f;

        private PlayerIdentity _local;
        private bool _lowArmed = true;
        private float _lowNext;
        private TrialPhase _phase;
        private bool _tunnelSaid;
        private bool _outsideSaid;

        private void Update()
        {
            MatchManager match = MatchManager.Instance;
            TrialManager trials = TrialManager.Instance;
            if (match == null || !match.IsSpawned || match.State != MatchState.Playing)
            {
                _lowArmed = true;
                return;
            }

            PlayerIdentity local = FindLocal();
            if (local == null || local.Parts == null)
            {
                return;
            }

            bool dead = local.Parts.Health.IsDead;
            WatchHealth(local, dead);
            if (trials == null || dead)
            {
                return;
            }

            if (trials.Phase != _phase)
            {
                _phase = trials.Phase;
                _tunnelSaid = false;
                _outsideSaid = false;
            }

            WatchTunnel(local, trials);
        }

        private void WatchHealth(PlayerIdentity local, bool dead)
        {
            float health = local.Parts.Health.Normalized;
            if (dead || health > 0.5f)
            {
                _lowArmed = true;
                return;
            }

            if (_lowArmed && health < LowHealthShare && Time.unscaledTime >= _lowNext)
            {
                _lowArmed = false;
                _lowNext = Time.unscaledTime + LowHealthCooldown;
                FatesVoice.SayEvent(FateEvents.LowHealth);
            }
        }

        private void WatchTunnel(PlayerIdentity local, TrialManager trials)
        {
            TrialPhase phase = trials.Phase;
            Vector3 position = local.transform.position;
            if ((phase == TrialPhase.Transit1 || phase == TrialPhase.Transit2) && !_tunnelSaid)
            {
                if (SpaceIn(trials.CurrentGroup, position) == 2)
                {
                    _tunnelSaid = true;
                    FatesVoice.SayEvent(FateEvents.TunnelRest);
                }
            }
            else if ((phase == TrialPhase.Window1 || phase == TrialPhase.Window2) && !_outsideSaid &&
                trials.HasClock && trials.Remaining <= 10f && trials.Remaining > 1f)
            {
                if (SpaceIn(trials.CurrentGroup, position) == 0)
                {
                    _outsideSaid = true;
                    FatesVoice.SayEvent(FateEvents.Outside10, true);
                }
            }
        }

        // 0 outside every tunnel of the group, else the tunnel space the point is in (2 = the hidden corridor).
        private static int SpaceIn(TunnelGroup group, Vector3 point)
        {
            foreach (Tunnel tunnel in Tunnel.All)
            {
                if (tunnel != null && tunnel.Group == group)
                {
                    int space = tunnel.SpaceOf(point);
                    if (space != 0)
                    {
                        return space;
                    }
                }
            }

            return 0;
        }

        private PlayerIdentity FindLocal()
        {
            if (_local != null && _local.IsSpawned)
            {
                return _local;
            }

            _local = null;
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (player.IsLocalHuman)
                {
                    _local = player;
                    break;
                }
            }

            return _local;
        }
    }
}
