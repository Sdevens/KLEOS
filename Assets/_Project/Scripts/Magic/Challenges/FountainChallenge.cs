using SurvivalGame.Player;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Poseidon (Unique), the Agora (Trial 2): the founder's fountain is dry. Three bronze aqueduct valves stand far
    /// apart in the city streets; open all three (E) and the fountain erupts. Anyone may open any valve, so rivals can
    /// share the work, but only the third valve wins the sigil, which lands at the fountain. Signal: a towering jet of
    /// water over the Agora. State: bits 0-2 valves open.
    /// </summary>
    public class FountainChallenge : GodChallenge
    {
        private const int Valves = 3;
        private const float ValveRadius = 300f;
        // On the main avenues (north, south, west), between the districts: the old 140 degrees put a valve on the
        // slope of the Acropolis, inside Zeus's challenge.
        private static readonly float[] ValveAngles = { 0f, 180f, 270f };
        private static readonly Color Bronze = new Color(0.72f, 0.5f, 0.25f);
        private static readonly Color Water = new Color(0.35f, 0.65f, 1f);

        private readonly ChallengeProp[] _valves = new ChallengeProp[Valves];
        private readonly Transform[] _wheels = new Transform[Valves];
        private readonly float[] _nextDrip = new float[Valves];
        private Transform _water;
        private Vector3 _fountain;
        // On the paving beside the basin, clear of the founder's statue standing in the middle.
        private Vector3 _rewardAt;

        public override God God => God.Poseidon;
        public override int Trial => 2;
        public override string Title => "Poseidon's Fountain";
        public override string Hint => "the fountain is dry. Open the 3 aqueduct valves in the city streets (marked with blue lights).";
        public override string SignalText => "The fountain of the Agora erupts: someone has won the sigil of Poseidon";
        public override Vector3 RewardPoint => _rewardAt;
        public override Vector3 DevSpot => _valves[0] != null ? _valves[0].transform.position + Vector3.back * 2f : Center;

        protected override Transform FindAnchor()
        {
            return ChallengeKit.Find("City", "Agora", "Fountain Basin");
        }

        protected override void Build(Transform holder, Transform basin)
        {
            _fountain = basin.position;
            _rewardAt = ChallengeKit.Walkable(_fountain + new Vector3(11.5f, 5f, 0f), 25f) + Vector3.up * 1.2f;
            _water = ChallengeKit.Find("City", "Agora", "Fountain Water");

            for (int i = 0; i < Valves; i++)
            {
                Vector3 guess = Quaternion.Euler(0f, ValveAngles[i], 0f) * Vector3.forward * ValveRadius;
                Vector3 foot = ChallengeKit.Walkable(guess + Vector3.up * 5f, 25f);
                _valves[i] = ChallengeKit.Prop(holder, this, i, foot + Vector3.up * 0.9f, $"Aqueduct Valve {i + 1}");
                ChallengeKit.Shape(_valves[i].transform, PrimitiveType.Cylinder, new Color(0.55f, 0.53f, 0.5f), foot + Vector3.up * 0.5f,
                    new Vector3(0.6f, 0.5f, 0.6f));
                Transform wheel = new GameObject("Wheel").transform;
                wheel.SetParent(_valves[i].transform, false);
                wheel.position = foot + Vector3.up * 1.15f;
                ChallengeKit.Shape(wheel, PrimitiveType.Cylinder, Bronze, wheel.position, new Vector3(0.9f, 0.05f, 0.9f), 0.3f);
                ChallengeKit.Shape(wheel, PrimitiveType.Cube, Bronze, wheel.position, new Vector3(0.95f, 0.08f, 0.1f), 0.3f);
                ChallengeKit.Shape(wheel, PrimitiveType.Cube, Bronze, wheel.position, new Vector3(0.1f, 0.08f, 0.95f), 0.3f);
                _wheels[i] = wheel;
                ChallengeKit.Glow(_valves[i].transform, foot + Vector3.up * 2.2f, Water, 10f, 2f);
            }
        }

        protected override void Draw(ChallengeSync s)
        {
            bool full = s.State == ChallengeStatus.Won;
            if (_water != null)
            {
                _water.gameObject.SetActive(full);
            }

            for (int i = 0; i < Valves; i++)
            {
                bool open = full || s.Has(i);
                Quaternion want = Quaternion.Euler(0f, open ? 270f : 0f, 0f);
                _wheels[i].localRotation = Quaternion.RotateTowards(_wheels[i].localRotation, want, 180f * Time.deltaTime);
                if (open && Time.time >= _nextDrip[i] && s.State != ChallengeStatus.Dormant)
                {
                    _nextDrip[i] = Time.time + 1.2f;
                    MagicVisuals.Burst(_wheels[i].position + Vector3.up * 0.3f, Water, 0.6f);
                }
            }
        }

        public override bool CanUse(int prop)
        {
            return base.CanUse(prop) && !State.Has(prop);
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            ChallengeSync s = State;
            int open = (s.Has(0) ? 1 : 0) + (s.Has(1) ? 1 : 0) + (s.Has(2) ? 1 : 0);
            return $"Open the aqueduct valve ({open} of {Valves} open)";
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            if (s.Has(prop))
            {
                return false;
            }

            s.SetBit(prop, true);
            s.Progress++;
            Manager.ServerEffect(Index, 0, _wheels[prop].position);
            if (s.Progress >= Valves)
            {
                Manager.ServerWin(Index);
            }
            else
            {
                Tell(player, $"Water rushes on toward the Agora. {s.Progress} of {Valves} valves open.");
            }

            return true;
        }

        public override void PlayEffect(int kind, Vector3 point)
        {
            MagicVisuals.Burst(point + Vector3.up * 0.5f, Water, 2f);
            SynthSounds.PlayAt(SynthSounds.Splash, point, 0.8f);
        }

        public override void PlaySignal(Vector3 reward)
        {
            SignalEffects.Jet(_fountain + Vector3.up, new Color(Water.r, Water.g, Water.b, 0.6f), 90f, 22f, 1.4f);
            MagicVisuals.Pillar(_fountain, Water, 45f, 3f, 30f);
            SynthSounds.PlayAt(SynthSounds.Splash, _fountain, 1f, true);
        }
    }
}
