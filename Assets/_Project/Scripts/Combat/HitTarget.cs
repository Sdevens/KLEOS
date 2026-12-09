using System.Collections.Generic;
using SurvivalGame.Networking;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Anything that can be hit. On the host it remembers where it was over the last moments,
    /// so a hit can be judged by what a lagging attacker actually saw on their screen.
    /// </summary>
    public abstract class HitTarget : NetworkBehaviour
    {
        // At 50 physics steps per second this remembers a bit over half a second.
        private const int HistoryLength = 32;

        private static readonly List<HitTarget> ActiveTargets = new List<HitTarget>();

        private readonly Vector3[] _positions = new Vector3[HistoryLength];
        private readonly float[] _times = new float[HistoryLength];
        private LatestNetworkTransform _networkTransform;
        private int _newest;
        private int _count;

        /// <summary>Every target currently in the game.</summary>
        public static IReadOnlyList<HitTarget> All => ActiveTargets;

        public abstract float Radius { get; }

        public abstract float Height { get; }

        /// <summary>
        /// How high above the feet a hit must be to count as a headshot. By default the top share of the
        /// body that the weapon asks for; players use the real position of their head.
        /// </summary>
        public virtual float GetHeadZoneBottom(float defaultFraction)
        {
            return Height * (1f - defaultFraction);
        }

        /// <summary>What an arrow stuck in this target should move with.</summary>
        public virtual Transform ArrowAnchor => transform;

        /// <summary>This target's health, or null if it can't die.</summary>
        public virtual Health Health => null;

        /// <summary>The newest position this computer knows about, skipping on-screen smoothing.</summary>
        public Vector3 LatestPosition => _networkTransform != null
            ? _networkTransform.LatestPosition
            : transform.position;

        public Quaternion LatestRotation => _networkTransform != null
            ? _networkTransform.LatestRotation
            : transform.rotation;

        /// <summary>Host only: applies a hit and reports what happened and how much damage was dealt.</summary>
        public abstract HitOutcome ReceiveHit(in HitInfo hit, out float damageDealt);

        /// <summary>An attacker's best guess at what a hit will do, used for instant effects.</summary>
        public abstract HitOutcome GuessOutcome(in HitInfo hit);

        /// <summary>Runs on every computer after a hit, for effects only.</summary>
        public abstract void ShowHit(HitOutcome outcome, float damage, Vector3 direction, bool isHeadshot = false);

        public override void OnNetworkSpawn()
        {
            TryGetComponent(out _networkTransform);
            _count = 0;
            ActiveTargets.Add(this);
        }

        public override void OnNetworkDespawn()
        {
            ActiveTargets.Remove(this);
        }

        public override void OnDestroy()
        {
            ActiveTargets.Remove(this);
            base.OnDestroy();
        }

        /// <summary>Host only: where an attacker saw this target, for judging their hit.</summary>
        public Vector3 GetPositionSeenBy(bool attackerIsHost, float rewind)
        {
            // The host moves its own bots, so on the host's screen they are not behind at all.
            return attackerIsHost && IsOwnedByServer ? LatestPosition : GetPositionAgo(rewind);
        }

        /// <summary>Host only: where this target was a moment ago.</summary>
        public Vector3 GetPositionAgo(float seconds)
        {
            Vector3 newerPosition = LatestPosition;
            float newerTime = Time.time;
            float wantedTime = Time.time - seconds;

            for (int i = 0; i < _count; i++)
            {
                int index = (_newest - i + HistoryLength) % HistoryLength;
                if (_times[index] <= wantedTime)
                {
                    float t = Mathf.InverseLerp(_times[index], newerTime, wantedTime);
                    return Vector3.Lerp(_positions[index], newerPosition, t);
                }

                newerPosition = _positions[index];
                newerTime = _times[index];
            }

            return newerPosition;
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            _newest = (_newest + 1) % HistoryLength;
            _positions[_newest] = LatestPosition;
            _times[_newest] = Time.time;
            _count = Mathf.Min(_count + 1, HistoryLength);
        }
    }
}
