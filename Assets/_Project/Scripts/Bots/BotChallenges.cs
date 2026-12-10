using SurvivalGame.Magic;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Bots
{
    /// <summary>
    /// Lets a bot try the simple god challenges (<see cref="GodChallenge.BotFriendly"/>: the forge, the orchard, the
    /// messenger's run) now and then: only when one is open and fairly near, with a chance per look, and it gives up
    /// after a while. It walks with the same body as everything else and presses E through the same interactor a
    /// person uses. Host only (bots live there).
    /// </summary>
    public class BotChallenges
    {
        private const float LookEvery = 12f;
        private const float Chance = 0.35f;
        private const float MaxDistance = 220f;
        private const float GiveUpSeconds = 120f;

        private readonly PlayerIdentity _identity;
        private GodChallenge _doing;
        private float _nextLook;
        private float _giveUpAt;

        public BotChallenges(PlayerIdentity identity)
        {
            _identity = identity;
        }

        public bool IsDoing => _doing != null;

        public void Reset()
        {
            _doing = null;
            _nextLook = Time.time + Random.Range(5f, 20f);
        }

        /// <summary>Whether the bot should be working on a challenge now (choosing one sometimes).</summary>
        public bool Wants()
        {
            ChallengeManager manager = ChallengeManager.Instance;
            if (manager == null)
            {
                _doing = null;
                return false;
            }

            if (_doing != null)
            {
                bool carrying = _doing.State.Holder == _identity.NetworkObjectId;
                if ((Time.time >= _giveUpAt && !carrying) || !_doing.TryBotStep(_identity, out _, out _))
                {
                    _doing = null;
                    _nextLook = Time.time + LookEvery * 3f;
                }

                return _doing != null;
            }

            if (Time.time < _nextLook)
            {
                return false;
            }

            _nextLook = Time.time + LookEvery;
            if (Random.value > Chance)
            {
                return false;
            }

            GodChallenge best = null;
            float bestDistance = MaxDistance;
            foreach (GodChallenge challenge in manager.Challenges)
            {
                if (!challenge.BotFriendly || !challenge.IsBuilt || !challenge.TryBotStep(_identity, out _, out _))
                {
                    continue;
                }

                float distance = Vector3.Distance(_identity.transform.position, challenge.Center);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = challenge;
                }
            }

            _doing = best;
            _giveUpAt = Time.time + GiveUpSeconds;
            return _doing != null;
        }

        /// <summary>The next step: where to walk, and the prop to press E on once within reach (null: only walk).</summary>
        public bool Step(out Vector3 walkTo, out ChallengeProp use)
        {
            walkTo = Vector3.zero;
            use = null;
            return _doing != null && _doing.TryBotStep(_identity, out walkTo, out use);
        }
    }
}
