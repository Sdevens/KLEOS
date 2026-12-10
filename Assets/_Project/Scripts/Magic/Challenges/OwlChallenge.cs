using System.Collections.Generic;
using SurvivalGame.Player;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Athena (Trial 1): a riddle carved on the omphalos at the Oracle's Grove points to one quiet landmark (a sight
    /// such as the Fallen Colossus, or a hidden grotto), where Athena's owl perches. Read the riddle (E), then find the
    /// owl and press E. The owl only gives its gift to someone who has read the riddle, so stumbling on it is not
    /// enough. It never perches at a place that holds another challenge or a loose blessing.
    /// Signal: an owl's cry heard across the island.
    /// State: Progress = the riddle (1 to 3: a sight, 4: a hidden grotto, 5: near the grove, 0: none), A/B/C where the owl perches.
    /// </summary>
    public class OwlChallenge : GodChallenge
    {
        private const int Stone = 0;
        private const int Owl = 1;
        private const int GrottoRiddle = 4;
        private const int NearbyRiddle = 5;
        private const float ClearOfOthers = 45f;

        // The sights the owl may use. Towns and Hermes' Beacon hold other challenges, so they are left out.
        private static readonly string[] Sights = { "The Fallen Colossus", "The South Watchtower", "The Old Aqueduct" };

        private static readonly string[] SightRiddles =
        {
            "\"A giant sleeps with his face in the grass. Ask his hand what it once held.\"",
            "\"Where the south was watched from stone, wise eyes now watch you.\"",
            "\"A river once ran on stone legs. Look where it carried no water.\"",
        };

        private static readonly Color Feather = new Color(0.55f, 0.5f, 0.42f);

        // Host only: who has read the riddle this match (player object ids).
        private readonly HashSet<ulong> _readers = new HashSet<ulong>();
        private ChallengeProp _stone;
        private ChallengeProp _owl;
        private Vector3 _owlAt;

        public override God God => God.Athena;
        public override int Trial => 1;
        public override string Title => "Athena's Riddle";
        public override string Hint => "read the riddle on the omphalos at the Oracle's Grove (E). It names the place where Athena's owl is hidden.";
        public override string SignalText => "An owl's cry rings across the island: someone has won Athena's sigil";
        public override Vector3 RewardPoint => _owl != null ? _owl.transform.position + Vector3.up * 0.4f : Center;
        public override Vector3 DevSpot => _owl != null && _owl.gameObject.activeSelf ? _owl.transform.position + Vector3.back * 2f : Center;

        public override IEnumerable<Vector3> KeepClearPoints()
        {
            yield return Center;

            // The stored perch (the owl model only appears a frame later), so blessings placed right after see it.
            ChallengeSync s = State;
            bool open = s.State == ChallengeStatus.Ready || s.State == ChallengeStatus.Active;
            if (open && s.Progress > 0)
            {
                yield return new Vector3(s.A, s.B, s.C);
            }
        }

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
            _owlAt = Vector3.zero;
        }

        protected override void Draw(ChallengeSync s)
        {
            bool open = s.State == ChallengeStatus.Ready || s.State == ChallengeStatus.Active;
            Vector3 at = open && s.Progress > 0 ? new Vector3(s.A, s.B, s.C) : Vector3.zero;
            if (at != _owlAt)
            {
                _owlAt = at;
                _owl.gameObject.SetActive(at != Vector3.zero);
                if (at != Vector3.zero)
                {
                    _owl.transform.position = at;
                }
            }
        }

        public override bool CanUse(int prop)
        {
            return base.CanUse(prop) && (prop == Stone || _owlAt != Vector3.zero);
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            return prop == Stone ? "Read the riddle" : "Approach Athena's owl";
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            if (prop == Stone)
            {
                if (s.Progress > 0)
                {
                    _readers.Add(player.NetworkObjectId);
                    Tell(player, "The riddle reads: " + RiddleText(s));
                }

                return false;
            }

            if (!_readers.Contains(player.NetworkObjectId))
            {
                Tell(player, "The owl only stares at you. Read Athena's riddle at the Oracle's Grove first.");
                return false;
            }

            Manager.ServerWin(Index);
            return true;
        }

        // Host only: the riddle's words, from the stored riddle and perch.
        private string RiddleText(ChallengeSync s)
        {
            if (s.Progress == NearbyRiddle)
            {
                string way = ChallengeKit.Compass(new Vector3(s.A, s.B, s.C) - Center);
                return $"\"Do not wander far, seeker. A short walk to the {way} of this stone, I watch.\"";
            }

            if (s.Progress >= 1 && s.Progress <= SightRiddles.Length)
            {
                return SightRiddles[s.Progress - 1];
            }

            string side = ChallengeKit.Compass(new Vector3(s.A, s.B, s.C));
            return $"\"In the {side} of the island, stones stand in a ring under a roof of rock. In that hidden hollow, I wait.\"";
        }

        public override void OnOpen(ref ChallengeSync s)
        {
            _readers.Clear();
            System.Random random = new System.Random(s.Seed);
            List<(int riddle, Vector3 spot)> choices = new List<(int, Vector3)>();
            foreach (Landmark landmark in Landmark.All)
            {
                if (landmark == null || !MapSections.IsOpen(landmark.transform.position))
                {
                    continue;
                }

                int riddle = landmark.Kind == LandmarkKind.Secret ? GrottoRiddle : System.Array.IndexOf(Sights, landmark.DisplayName) + 1;
                if (riddle <= 0)
                {
                    continue;
                }

                float angle = random.Next(360);
                float off = landmark.Kind == LandmarkKind.Secret ? 1.5f : Mathf.Min(10f, landmark.Radius * 0.4f);
                Vector3 spot = ChallengeKit.Walkable(landmark.transform.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * off, 10f);
                if (ChallengeManager.IsNearChallenge(spot, ClearOfOthers, this) || SigilPlacer.IsNearPlaced(spot, 20f))
                {
                    continue;
                }

                choices.Add((riddle, spot));
            }

            if (choices.Count == 0)
            {
                // Nowhere fitting in the open sections: perch beside the omphalos's grove, a short walk off.
                choices.Add((NearbyRiddle, ChallengeKit.Walkable(Center + Quaternion.Euler(0f, random.Next(360), 0f) * Vector3.forward * 60f, 20f)));
            }

            (int chosen, Vector3 perch) = choices[random.Next(choices.Count)];
            s.Progress = (byte)chosen;
            s.A = perch.x;
            s.B = perch.y;
            s.C = perch.z;
        }

        public override void OnClose()
        {
            _readers.Clear();
        }

        public override void PlaySignal(Vector3 reward)
        {
            MagicVisuals.Burst(reward + Vector3.up, Feather, 2.5f);
            SynthSounds.PlayAt(SynthSounds.Owl, reward, 1f, true);
        }
    }
}
