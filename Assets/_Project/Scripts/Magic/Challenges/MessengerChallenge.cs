using SurvivalGame.Player;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Hermes, Triodos (Trial 1): take the herm's message at the crossroads and carry it to the foot of Hermes'
    /// Beacon on the north-west cliff before the timer runs out (about 117 m away; running makes it, walking does
    /// not). Signal: the Beacon blazes up. State: Holder carries the message, Until its deadline.
    /// </summary>
    public class MessengerChallenge : GodChallenge
    {
        private const int Herm = 0;
        private const int Beacon = 1;
        private const float Seconds = 30f;
        private static readonly Color Scroll = new Color(1f, 0.92f, 0.6f);
        private static readonly Color Fire = new Color(1f, 0.55f, 0.15f);

        private ChallengeProp _herm;
        private ChallengeProp _beacon;
        private Vector3 _fireBowl;
        private float _retryAt;

        public override God God => God.Hermes;
        public override int Trial => 1;
        public override string Title => "The Messenger's Run";
        public override string Hint => $"take the herm's message and carry it to the foot of Hermes' Beacon on the north-west cliff within {Seconds:0} s.";
        public override string SignalText => "Hermes' Beacon blazes on the north-west cliff: someone has won Hermes's sigil";
        public override bool BotFriendly => true;
        public override Vector3 RewardPoint => _beacon != null ? _beacon.transform.position + Vector3.up * 0.6f : Center;

        public override System.Collections.Generic.IEnumerable<Vector3> KeepClearPoints()
        {
            yield return Center;
            if (_beacon != null)
            {
                yield return _beacon.transform.position;
            }
        }

        protected override Transform FindAnchor()
        {
            return ChallengeKit.Find("Outskirts", "Herm Shrine", "Herm Pillar");
        }

        protected override void Build(Transform holder, Transform herm)
        {
            Vector3 front = ChallengeKit.Walkable(herm.position + new Vector3(1.6f, 0f, -1.6f), 4f);
            _herm = ChallengeKit.Prop(holder, this, Herm, front + Vector3.up * 0.9f, "Herm's Message");
            ChallengeKit.Shape(_herm.transform, PrimitiveType.Cylinder, Scroll, front + Vector3.up * 1.1f, new Vector3(0.18f, 0.3f, 0.18f), 1f)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            ChallengeKit.Shape(_herm.transform, PrimitiveType.Cube, new Color(0.6f, 0.58f, 0.55f), front + Vector3.up * 0.45f, new Vector3(0.5f, 0.9f, 0.5f));

            Transform landmark = ChallengeKit.Find("Outskirts", "Hermes' Beacon", "Hermes' Beacon (Landmark)");
            Transform bowl = ChallengeKit.Find("Outskirts", "Hermes' Beacon", "Fire Bowl");
            _fireBowl = bowl != null ? bowl.position : herm.position + Vector3.up * 10f;
            Vector3 foot = landmark != null ? ChallengeKit.Walkable(landmark.position + (herm.position - landmark.position).normalized * 6f, 10f)
                : herm.position + Vector3.forward * 100f;
            _beacon = ChallengeKit.Prop(holder, this, Beacon, foot + Vector3.up * 0.7f, "Beacon Brazier");
            ChallengeKit.Shape(_beacon.transform, PrimitiveType.Cylinder, new Color(0.4f, 0.35f, 0.3f), foot + Vector3.up * 0.5f, new Vector3(1.1f, 0.5f, 1.1f));
            ChallengeKit.Shape(_beacon.transform, PrimitiveType.Cylinder, new Color(0.2f, 0.18f, 0.16f), foot + Vector3.up * 1.05f, new Vector3(0.9f, 0.08f, 0.9f));
        }

        public override bool IsAvailableTo(int prop, PlayerIdentity player)
        {
            ChallengeSync s = State;
            return prop == Herm ? s.Holder == 0 && Time.time >= _retryAt : IsHolder(s, player);
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            ChallengeSync s = State;
            if (prop == Herm)
            {
                return s.Holder == 0 ? $"Take the message (run it to the Beacon in {Seconds:0} s)" : "Someone is running the message";
            }

            return IsHolder(s, player) ? "Deliver the message: light the beacon" : "The beacon brazier (bring the herm's message)";
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            if (prop == Herm)
            {
                if (s.Holder != 0)
                {
                    return false;
                }

                s.Holder = player.NetworkObjectId;
                s.Until = Now + Seconds;
                s.State = ChallengeStatus.Active;
                Tell(player, "Run! Carry the message to Hermes' Beacon on the north-west cliff.");
                return true;
            }

            if (!IsHolder(s, player) || Now > s.Until)
            {
                return false;
            }

            Manager.ServerWin(Index);
            return true;
        }

        public override bool ServerTick(ref ChallengeSync s)
        {
            if (s.State == ChallengeStatus.Active && Now > s.Until)
            {
                Tell(Find(s.Holder), "Too slow: the message is lost. Take a new one at the herm.");
                s.Holder = 0;
                s.Until = 0.0;
                s.State = ChallengeStatus.Ready;
                _retryAt = Time.time + 3f;
                return true;
            }

            return false;
        }

        public override bool ShowsCarried(ChallengeSync s, out Color color)
        {
            color = Scroll;
            return s.State == ChallengeStatus.Active;
        }

        public override string TimerLabel(ChallengeSync s)
        {
            return s.State == ChallengeStatus.Active ? $"Deliver the message: {Mathf.Max(0f, (float)(s.Until - Now)):0} s" : string.Empty;
        }

        public override void PlaySignal(Vector3 reward)
        {
            MagicVisuals.Pillar(_fireBowl, Fire, 60f, 3.5f, 120f);
            SignalEffects.Smoke(_fireBowl + Vector3.up * 4f, new Color(0.25f, 0.22f, 0.2f, 0.7f), 120f);
            SynthSounds.PlayAt(SynthSounds.Horn, _fireBowl, 1f, true);
        }

        public override bool TryBotStep(PlayerIdentity bot, out Vector3 walkTo, out ChallengeProp use)
        {
            ChallengeSync s = State;
            walkTo = Vector3.zero;
            use = null;
            if (!IsBuilt)
            {
                return false;
            }

            if (IsHolder(s, bot))
            {
                use = _beacon;
                walkTo = _beacon.transform.position;
                return true;
            }

            if (s.Holder != 0 || Time.time < _retryAt)
            {
                return false;
            }

            use = _herm;
            walkTo = _herm.transform.position;
            return true;
        }
    }
}
