using System.Collections.Generic;
using SurvivalGame.Combat;
using SurvivalGame.Player;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Zeus (Unique), the Acropolis (Trial 2): the altar before the temple accepts a challenger only while the
    /// storm rages. Then lightning hunts the challenger for 25 s: each strike is marked on the ground a moment before
    /// it falls (anyone standing in the circle is hurt). Stay near the altar and keep moving. Signal: thunder over
    /// the whole island. State: Holder the challenger, Until the end of the trial by lightning.
    /// </summary>
    public class StormChallenge : GodChallenge
    {
        private const int Altar = 0;
        private const float Seconds = 25f;
        private const float StayRadius = 20f;
        private const float StrikeEvery = 1.7f;
        private const float WarnSeconds = 1.1f;
        private const float StrikeRadius = 3f;
        private const float StrikeDamage = 26f;
        private static readonly Color Bolt = new Color(0.75f, 0.85f, 1f);

        private struct Strike
        {
            public Vector3 Point;
            public float At;
        }

        private readonly List<Strike> _strikes = new List<Strike>();
        private ChallengeProp _altar;
        private float _nextStrike;

        public override God God => God.Zeus;
        public override int Trial => 2;
        public override string Title => "The Altar of Zeus";
        public override bool AvailableNow => SkyClock.IsStorm;
        public override string WaitText => "only during a storm";
        public override string Hint => "during a storm, call on Zeus at the Acropolis altar and survive his lightning for 25 s.";
        public override string SignalText => "Thunder shakes the whole island from the Acropolis: someone has won the sigil of Zeus";
        public override Vector3 RewardPoint => _altar != null ? _altar.transform.position + Vector3.up * 0.9f : Center;

        protected override Transform FindAnchor()
        {
            // The Acropolis's own temple (the civic quarter has temples too).
            Transform temple = ChallengeKit.Find("City", "Acropolis", "Temple");
            return temple != null ? temple.Find("Platform") : null;
        }

        // In the open in front of the temple steps (the temple faces the middle of the city), under the sky.
        protected override Vector3 AnchorPoint(Transform anchor)
        {
            Vector3 toMiddle = -anchor.position;
            toMiddle.y = 0f;
            return ChallengeKit.Ground(anchor.position + toMiddle.normalized * 25f + Vector3.up * 4f, 8f);
        }

        protected override void Build(Transform holder, Transform platform)
        {
            Vector3 top = AnchorPoint(platform);
            _altar = ChallengeKit.Prop(holder, this, Altar, top + Vector3.up * 0.8f, "Altar of Zeus");
            ChallengeKit.Shape(_altar.transform, PrimitiveType.Cube, new Color(0.9f, 0.9f, 0.86f), top + Vector3.up * 0.55f, new Vector3(1.6f, 1.1f, 1f));
            ChallengeKit.Shape(_altar.transform, PrimitiveType.Cube, new Color(1f, 0.85f, 0.3f), top + Vector3.up * 1.2f, new Vector3(0.12f, 0.6f, 0.12f), 3f)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
            ChallengeKit.Glow(_altar.transform, top + Vector3.up * 1.8f, Bolt, 8f, 1.2f);
        }

        public override bool IsAvailableTo(int prop, PlayerIdentity player)
        {
            return State.Holder == 0 && SkyClock.IsStorm;
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            if (State.Holder != 0)
            {
                return "Zeus is testing a challenger";
            }

            return SkyClock.IsStorm ? "Call on Zeus (survive his lightning)" : "The altar is silent: Zeus answers only in a storm";
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            if (s.Holder != 0 || !SkyClock.IsStorm)
            {
                return false;
            }

            s.Holder = player.NetworkObjectId;
            s.Until = Now + Seconds;
            s.State = ChallengeStatus.Active;
            _strikes.Clear();
            _nextStrike = Time.time + 1.5f;
            Tell(player, "Zeus answers! Survive his lightning, and stay near the altar.");
            return true;
        }

        public override bool ServerTick(ref ChallengeSync s)
        {
            if (s.State != ChallengeStatus.Active)
            {
                return false;
            }

            PlayerIdentity challenger = Find(s.Holder);
            if (!Near(challenger, Center, StayRadius))
            {
                Tell(challenger, "You fled the altar. Zeus turns away.");
                OnHolderLost(ref s);
                return true;
            }

            if (Now >= s.Until)
            {
                Manager.ServerWin(Index);
                return false;
            }

            // Mark a strike near the challenger.
            if (Time.time >= _nextStrike)
            {
                _nextStrike = Time.time + StrikeEvery * Random.Range(0.75f, 1.15f);
                Vector2 jitter = Random.insideUnitCircle * 2.5f;
                Vector3 point = ChallengeKit.Ground(challenger.transform.position + new Vector3(jitter.x, 2f, jitter.y), 6f);
                _strikes.Add(new Strike { Point = point, At = Time.time + WarnSeconds });
                Manager.ServerEffect(Index, 0, point);
            }

            for (int i = _strikes.Count - 1; i >= 0; i--)
            {
                if (Time.time < _strikes[i].At)
                {
                    continue;
                }

                Vector3 point = _strikes[i].Point;
                _strikes.RemoveAt(i);
                Manager.ServerEffect(Index, 1, point);
                foreach (HitTarget target in new List<HitTarget>(HitTarget.All))
                {
                    if (target == null)
                    {
                        continue;
                    }

                    Vector3 offset = target.transform.position - point;
                    offset.y = 0f;
                    if (offset.magnitude <= StrikeRadius + target.Radius)
                    {
                        HitInfo hit = new HitInfo(StrikeDamage, offset.normalized, 4f, false, 0f, HitReaction.Stagger, true);
                        target.ReceiveHit(hit, out float _);
                    }
                }
            }

            return false;
        }

        public override void OnHolderLost(ref ChallengeSync s)
        {
            _strikes.Clear();
            base.OnHolderLost(ref s);
        }

        public override void OnClose()
        {
            _strikes.Clear();
        }

        public override string TimerLabel(ChallengeSync s)
        {
            return s.State == ChallengeStatus.Active ? $"Survive Zeus's lightning: {Mathf.Max(0f, (float)(s.Until - Now)):0} s" : string.Empty;
        }

        public override void PlayEffect(int kind, Vector3 point)
        {
            if (kind == 0)
            {
                // The warning: a bright circle on the ground that fills before the strike.
                GameObject ring = ChallengeKit.Shape(null, PrimitiveType.Cylinder, new Color(Bolt.r, Bolt.g, Bolt.b, 0.35f),
                    point + Vector3.up * 0.05f, new Vector3(StrikeRadius * 2f, 0.02f, StrikeRadius * 2f), 0f, false, true);
                ring.name = "Lightning Warning";
                GameObject core = ChallengeKit.Shape(null, PrimitiveType.Cylinder, new Color(1f, 1f, 1f, 0.5f),
                    point + Vector3.up * 0.07f, new Vector3(0.6f, 0.02f, 0.6f), 0f, false, true);
                core.AddComponent<GrowAndVanish>().Setup(new Vector3(StrikeRadius * 2f, 0.02f, StrikeRadius * 2f), WarnSeconds);
                Object.Destroy(ring, WarnSeconds + 0.05f);
                Object.Destroy(core, WarnSeconds + 0.05f);
                return;
            }

            MagicVisuals.Pillar(point, Bolt, 70f, 0.8f, 0.35f);
            MagicVisuals.Burst(point + Vector3.up * 0.5f, Bolt, 2.5f);
            SkyVisuals.Flash(0.8f);
            SynthSounds.PlayAt(SynthSounds.Thunder, point, 0.8f);
        }

        public override void PlaySignal(Vector3 reward)
        {
            SkyVisuals.Flash(1.2f);
            MagicVisuals.Pillar(reward, Bolt, 200f, 2.5f, 20f);
            SynthSounds.PlayAt(SynthSounds.Thunder, reward, 1f, true);
        }
    }
}
