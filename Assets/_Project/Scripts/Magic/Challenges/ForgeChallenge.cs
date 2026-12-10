using System.Collections.Generic;
using SurvivalGame.Player;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Hephaestus, Kaminos (Trial 1): carry 3 lumps of ore, one at a time, from the slag heaps into the crucible at
    /// the Great Forge's hearth, then work the bellows for 5 s without leaving them. Signal: thick smoke from the
    /// great chimney. State: bits 0-2 ore taken, Progress ore delivered, A the carried ore (1-3, 0 none), Until the
    /// end of pumping.
    /// </summary>
    public class ForgeChallenge : GodChallenge
    {
        private const int OreCount = 3;
        private const int Crucible = 3;
        private const int Bellows = 4;
        private const float PumpSeconds = 5f;
        private const float PumpReach = 3.5f;
        private static readonly Color OreColor = new Color(0.85f, 0.35f, 0.12f);

        private readonly ChallengeProp[] _ore = new ChallengeProp[OreCount];
        private ChallengeProp _crucible;
        private ChallengeProp _bellows;
        private readonly List<GameObject> _filled = new List<GameObject>();
        private Transform _bag;
        private Light _hearthLight;
        private Vector3 _chimneyTop;
        private Vector3 _reward;

        public override God God => God.Hephaestus;
        public override int Trial => 1;
        public override string Title => "The Great Forge of Kaminos";
        public override string Hint => "carry 3 ore from the slag heaps into the forge's crucible, then work the bellows for 5 s.";
        public override string SignalText => "Thick smoke pours from the Great Forge of Kaminos: someone has won Hephaestus's sigil";
        public override bool BotFriendly => true;
        public override Vector3 RewardPoint => _reward;

        protected override Transform FindAnchor()
        {
            return ChallengeKit.Find("Outskirts", "Great Forge", "Great Hearth");
        }

        protected override void Build(Transform holder, Transform hearth)
        {
            Transform forgeFloor = ChallengeKit.Find("Outskirts", "Great Forge", "Floor");
            Transform chimney = ChallengeKit.Find("Outskirts", "Great Forge", "Great Chimney");
            Transform bellows = ChallengeKit.Find("Outskirts", "Great Forge", "Bellows");
            Transform altar = ChallengeKit.Find("Outskirts", "Forge Plaza", "Anvil Altar");
            Vector3 inside = forgeFloor != null ? forgeFloor.position : hearth.position;
            _chimneyTop = chimney != null ? chimney.position + Vector3.up * chimney.lossyScale.y * 0.5f : hearth.position + Vector3.up * 25f;
            _reward = altar != null ? altar.position + Vector3.up * 0.4f : inside;

            // Ore on three of the slag heaps, on the side facing the plaza.
            List<Transform> mounds = ChallengeKit.FindAll("Outskirts", "Slag Yard", "Mound");
            Vector3 plaza = altar != null ? altar.position : inside;
            for (int i = 0; i < OreCount; i++)
            {
                Vector3 spot;
                if (mounds.Count > 0)
                {
                    Transform mound = mounds[(i * 2) % mounds.Count];
                    Vector3 toward = plaza - mound.position;
                    toward.y = 0f;
                    spot = mound.position + toward.normalized * (mound.lossyScale.x * 0.5f + 0.8f);
                }
                else
                {
                    spot = inside + Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 25f;
                }

                spot = ChallengeKit.Ground(spot);
                _ore[i] = ChallengeKit.Prop(holder, this, i, spot + Vector3.up * 0.35f, "Ore");
                ChallengeKit.Shape(_ore[i].transform, PrimitiveType.Sphere, OreColor, spot + Vector3.up * 0.35f,
                    new Vector3(0.7f, 0.5f, 0.6f), 1.6f);
                ChallengeKit.Glow(_ore[i].transform, spot + Vector3.up * 1f, OreColor, 4f, 1.5f);
            }

            // The crucible in front of the hearth, inside the forge.
            Vector3 front = ChallengeKit.Ground(Vector3.Lerp(hearth.position, inside, 0.55f) + Vector3.up * 2f, 4f);
            _crucible = ChallengeKit.Prop(holder, this, Crucible, front + Vector3.up * 0.5f, "Crucible");
            ChallengeKit.Shape(_crucible.transform, PrimitiveType.Cylinder, new Color(0.25f, 0.22f, 0.2f), front + Vector3.up * 0.45f,
                new Vector3(1.2f, 0.45f, 1.2f));
            _bag = new GameObject("Filled").transform;
            _bag.SetParent(_crucible.transform, false);
            for (int i = 0; i < OreCount; i++)
            {
                GameObject lump = ChallengeKit.Shape(_bag, PrimitiveType.Sphere, OreColor,
                    front + Vector3.up * 0.95f + Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 0.28f, Vector3.one * 0.35f, 2.5f);
                _filled.Add(lump);
            }

            _hearthLight = ChallengeKit.Glow(holder, hearth.position + Vector3.up * 1.5f, new Color(1f, 0.5f, 0.15f), 14f, 0.5f);

            Vector3 bellowsPoint = bellows != null ? bellows.position : front + Vector3.right * 3f;
            _bellows = ChallengeKit.Prop(holder, this, Bellows, bellowsPoint, "Bellows Handle");
            ChallengeKit.Shape(_bellows.transform, PrimitiveType.Cube, new Color(0.45f, 0.3f, 0.18f), bellowsPoint + Vector3.up * 0.9f,
                new Vector3(0.2f, 0.9f, 0.2f));
        }

        protected override void Draw(ChallengeSync s)
        {
            bool open = s.State == ChallengeStatus.Ready || s.State == ChallengeStatus.Active;
            for (int i = 0; i < OreCount; i++)
            {
                _ore[i].gameObject.SetActive(open && !s.Has(i));
            }

            for (int i = 0; i < _filled.Count; i++)
            {
                _filled[i].SetActive(s.State == ChallengeStatus.Won || (open && i < s.Progress));
            }

            float roar = s.State == ChallengeStatus.Active ? 4f + 2f * Mathf.Sin(Time.time * 10f) : s.State == ChallengeStatus.Won ? 5f : 0.5f + s.Progress;
            _hearthLight.intensity = Mathf.MoveTowards(_hearthLight.intensity, roar, Time.deltaTime * 8f);
            float pump = s.State == ChallengeStatus.Active ? 0.75f + 0.25f * Mathf.Sin(Time.time * 9f) : 1f;
            _bellows.transform.GetChild(0).localScale = new Vector3(0.2f, 0.9f * pump, 0.2f);
        }

        public override bool CanUse(int prop)
        {
            ChallengeSync s = State;
            if (!base.CanUse(prop))
            {
                return false;
            }

            if (prop < OreCount)
            {
                return !s.Has(prop);
            }

            return prop == Crucible ? s.Progress < OreCount : s.State != ChallengeStatus.Active;
        }

        public override bool IsAvailableTo(int prop, PlayerIdentity player)
        {
            ChallengeSync s = State;
            if (prop < OreCount)
            {
                return s.Holder == 0;
            }

            if (prop == Crucible)
            {
                return IsHolder(s, player) && s.A > 0f;
            }

            return s.Progress >= OreCount && s.Holder == 0;
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            ChallengeSync s = State;
            if (prop < OreCount)
            {
                return s.Holder == 0 ? "Take the ore" : "Someone is already carrying ore";
            }

            if (prop == Crucible)
            {
                return IsHolder(s, player) && s.A > 0f ? "Put the ore in the crucible" : $"Crucible: {s.Progress} of {OreCount} ore";
            }

            return s.Progress >= OreCount ? "Work the bellows (stay 5 s)" : "The forge is cold: bring ore first";
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            if (prop < OreCount)
            {
                if (s.Holder != 0 || s.Has(prop))
                {
                    return false;
                }

                s.Holder = player.NetworkObjectId;
                s.A = prop + 1;
                s.SetBit(prop, true);
                Tell(player, "Ore taken. Carry it into the Great Forge.");
                return true;
            }

            if (prop == Crucible)
            {
                if (!IsHolder(s, player) || s.A <= 0f)
                {
                    return false;
                }

                s.Progress++;
                s.A = 0f;
                s.Holder = 0;
                Tell(player, s.Progress >= OreCount ? "The crucible is full. Work the bellows!" : $"Ore {s.Progress} of {OreCount}.");
                return true;
            }

            if (s.Progress < OreCount || s.Holder != 0)
            {
                return false;
            }

            s.Holder = player.NetworkObjectId;
            s.Until = Now + PumpSeconds;
            s.State = ChallengeStatus.Active;
            return true;
        }

        public override bool ServerTick(ref ChallengeSync s)
        {
            if (s.State != ChallengeStatus.Active)
            {
                return false;
            }

            PlayerIdentity pumper = Find(s.Holder);
            if (!Near(pumper, _bellows.transform.position, PumpReach))
            {
                Tell(pumper, "You let go of the bellows. Start again.");
                s.Holder = 0;
                s.Until = 0.0;
                s.State = ChallengeStatus.Ready;
                return true;
            }

            if (Now >= s.Until)
            {
                Manager.ServerWin(Index);
            }

            return false;
        }

        public override void OnHolderLost(ref ChallengeSync s)
        {
            // Dropped ore goes back to its heap.
            if (s.A > 0f)
            {
                s.SetBit((int)s.A - 1, false);
                s.A = 0f;
            }

            base.OnHolderLost(ref s);
        }

        public override bool ShowsCarried(ChallengeSync s, out Color color)
        {
            color = OreColor;
            return s.A > 0f;
        }

        public override string TimerLabel(ChallengeSync s)
        {
            return s.State == ChallengeStatus.Active ? $"Work the bellows: {Mathf.Max(0f, (float)(s.Until - Now)):0.0} s" : string.Empty;
        }

        public override void PlaySignal(Vector3 reward)
        {
            SignalEffects.Smoke(_chimneyTop, new Color(0.12f, 0.11f, 0.1f, 0.85f), 120f);
            SynthSounds.PlayAt(SynthSounds.Bellows, _chimneyTop, 1f, true);
            SynthSounds.PlayAt(SynthSounds.Horn, _chimneyTop, 0.7f, true);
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
                use = s.State == ChallengeStatus.Active ? null : _crucible;
                walkTo = s.State == ChallengeStatus.Active ? _bellows.transform.position : _crucible.transform.position;
                return true;
            }

            if (s.Holder != 0)
            {
                return false;
            }

            if (s.Progress >= OreCount)
            {
                use = _bellows;
                walkTo = _bellows.transform.position;
                return true;
            }

            for (int i = 0; i < OreCount; i++)
            {
                if (!s.Has(i))
                {
                    use = _ore[i];
                    walkTo = _ore[i].transform.position;
                    return true;
                }
            }

            return false;
        }
    }
}
