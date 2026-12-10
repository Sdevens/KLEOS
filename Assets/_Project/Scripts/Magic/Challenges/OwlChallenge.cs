using SurvivalGame.Player;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Athena (Trial 1): a riddle carved on the omphalos at the Oracle's Grove points to one of the island's
    /// landmarks, where Athena's owl perches, small and hidden. Find it and press E. Each match the owl is at a
    /// different landmark in the open part of the map. Signal: an owl's cry heard across the island.
    /// State: Progress = the landmark (1 to 8, 0: none).
    /// </summary>
    public class OwlChallenge : GodChallenge
    {
        private const int Stone = 0;
        private const int Owl = 1;

        private static readonly string[] Places =
        {
            "The Fallen Colossus", "The South Watchtower", "The Old Aqueduct", "Hermes' Beacon",
            "Kaminos", "Sitaria", "Triodos", "Phoibeion",
        };

        private static readonly string[] Riddles =
        {
            "\"A giant sleeps with his face in the grass. Ask his hand what it once held.\"",
            "\"Where the south was watched from stone, wise eyes now watch you.\"",
            "\"A river once ran on stone legs. Look where it carried no water.\"",
            "\"The messenger's fire looks over the cliff and the sea. So do I.\"",
            "\"Where bronze is born in smoke and hammer-song, I keep my feathers clean.\"",
            "\"Among the grain and the threshing stones, a grey bird gleans.\"",
            "\"Where three roads meet and traders call, I perch above it all.\"",
            "\"Climb to the god of the sun; the night bird waits in his court.\"",
        };

        private static readonly Color Feather = new Color(0.55f, 0.5f, 0.42f);

        private ChallengeProp _stone;
        private ChallengeProp _owl;
        private int _owlAt;

        public override God God => God.Athena;
        public override int Trial => 1;
        public override string Title => "Athena's Riddle";
        public override string Hint => "read the riddle on the omphalos (E). It points to the landmark where Athena's owl is hidden.";
        public override string SignalText => "An owl's cry rings across the island: someone has won Athena's sigil";
        public override Vector3 RewardPoint => _owl != null ? _owl.transform.position + Vector3.up * 0.4f : Center;
        public override Vector3 DevSpot => _owl != null && _owl.gameObject.activeSelf ? _owl.transform.position + Vector3.back * 2f : Center;

        protected override Transform FindAnchor()
        {
            return ChallengeKit.Find("Outskirts", "Oracle's Grove", "Omphalos");
        }

        protected override void Build(Transform holder, Transform omphalos)
        {
            Vector3 front = ChallengeKit.Walkable(omphalos.position + Vector3.back * 2.2f, 4f);
            _stone = ChallengeKit.Prop(holder, this, Stone, front + Vector3.up * 0.8f, "Riddle Stone");
            ChallengeKit.Shape(_stone.transform, PrimitiveType.Cube, new Color(0.85f, 0.83f, 0.78f), front + Vector3.up * 0.6f,
                new Vector3(1.2f, 1.2f, 0.25f));
            ChallengeKit.Shape(_stone.transform, PrimitiveType.Cube, new Color(0.3f, 0.3f, 0.35f), front + Vector3.up * 0.7f + Vector3.back * 0.13f,
                new Vector3(0.9f, 0.7f, 0.02f));

            _owl = ChallengeKit.Prop(holder, this, Owl, front, "Athena's Owl");
            ChallengeKit.Shape(_owl.transform, PrimitiveType.Cylinder, new Color(0.45f, 0.42f, 0.38f), front + Vector3.up * 0.6f, new Vector3(0.25f, 0.6f, 0.25f));
            ChallengeKit.Shape(_owl.transform, PrimitiveType.Capsule, Feather, front + Vector3.up * 1.45f, new Vector3(0.32f, 0.25f, 0.3f));
            ChallengeKit.Shape(_owl.transform, PrimitiveType.Sphere, Feather, front + Vector3.up * 1.78f, Vector3.one * 0.26f);
            for (int side = -1; side <= 1; side += 2)
            {
                ChallengeKit.Shape(_owl.transform, PrimitiveType.Sphere, new Color(1f, 0.85f, 0.3f), front + new Vector3(0.07f * side, 1.8f, 0.11f), Vector3.one * 0.07f, 3f);
            }

            _owl.gameObject.SetActive(false);
            _owlAt = 0;
        }

        protected override void Draw(ChallengeSync s)
        {
            bool open = s.State == ChallengeStatus.Ready || s.State == ChallengeStatus.Active;
            int at = open ? s.Progress : 0;
            if (at != _owlAt)
            {
                _owlAt = at;
                Vector3 spot;
                if (at > 0 && TryOwlSpot(at - 1, s.Seed, out spot))
                {
                    _owl.transform.position = spot;
                    _owl.gameObject.SetActive(true);
                }
                else
                {
                    _owl.gameObject.SetActive(false);
                }
            }
        }

        // The owl perches a few meters off the landmark's middle, on a little post. Same on every computer.
        private static bool TryOwlSpot(int place, int seed, out Vector3 spot)
        {
            spot = Vector3.zero;
            foreach (Landmark landmark in Landmark.All)
            {
                if (landmark != null && landmark.DisplayName == Places[place])
                {
                    float angle = (seed % 360 + 360) % 360;
                    Vector3 guess = landmark.transform.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * Mathf.Min(10f, landmark.Radius * 0.4f);
                    spot = ChallengeKit.Walkable(guess, 10f);
                    return true;
                }
            }

            return false;
        }

        public override bool CanUse(int prop)
        {
            return base.CanUse(prop) && (prop == Stone || _owlAt > 0);
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            return prop == Stone ? "Read the riddle" : "Take Athena's owl's gift";
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            if (prop == Stone)
            {
                if (s.Progress > 0)
                {
                    Tell(player, "The riddle reads: " + Riddles[s.Progress - 1]);
                }

                return false;
            }

            Manager.ServerWin(Index);
            return true;
        }

        public override void OnOpen(ref ChallengeSync s)
        {
            // An owl at a landmark in the open part of the map.
            System.Random random = new System.Random(s.Seed);
            int start = random.Next(Places.Length);
            for (int i = 0; i < Places.Length; i++)
            {
                int place = (start + i) % Places.Length;
                foreach (Landmark landmark in Landmark.All)
                {
                    if (landmark != null && landmark.DisplayName == Places[place] && MapSections.IsOpen(landmark.transform.position))
                    {
                        s.Progress = (byte)(place + 1);
                        return;
                    }
                }
            }

            s.Progress = (byte)(start + 1);
        }

        public override void PlaySignal(Vector3 reward)
        {
            MagicVisuals.Burst(reward + Vector3.up, Feather, 2.5f);
            SynthSounds.PlayAt(SynthSounds.Owl, reward, 1f, true);
        }
    }
}
