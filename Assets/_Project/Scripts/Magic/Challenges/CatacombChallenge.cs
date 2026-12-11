using SurvivalGame.Player;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Hades (Unique), the Potters' Quarter (Trial 2): a sealed stone door to the catacombs stands among the kilns.
    /// The ferryman's fee opens it: an obol coin lies somewhere in the city streets (a faint violet glow; a different
    /// place each match). Carry it to the door and pay; the door sinks into the ground and the sigil waits on the
    /// threshold. Signal: a ghostly wail and mist over the quarter. State: Holder carries the obol.
    /// </summary>
    public class CatacombChallenge : GodChallenge
    {
        private const int Obol = 0;
        private const int Door = 1;
        private static readonly Color Shade = new Color(0.55f, 0.35f, 0.85f);
        private static readonly Color Silver = new Color(0.85f, 0.85f, 0.8f);

        private ChallengeProp _obol;
        private ChallengeProp _door;
        private Transform _slab;
        private Vector3 _slabShut;
        private Vector3 _threshold;
        private int _obolSeed;

        public override God God => God.Hades;
        public override int Trial => 2;
        public override string Title => "The Sealed Catacombs";
        public override string Hint => "the door below the Potters' Quarter opens for the ferryman's fee. Find the obol coin somewhere in the city.";
        public override string SignalText => "A ghostly wail rises from the Potters' Quarter: someone has won the sigil of Hades";
        public override bool BotFriendly => false;
        public override Vector3 RewardPoint => _threshold + Vector3.up * 0.5f;
        public override Vector3 DevSpot => _obol != null && _obol.gameObject.activeSelf ? _obol.transform.position + Vector3.back * 2f : Center;

        protected override Transform FindAnchor()
        {
            return ChallengeKit.Find("City", "Potters Quarter", "The Potters' Quarter (Landmark)");
        }

        protected override void Build(Transform holder, Transform quarter)
        {
            // The door faces the city's middle, a little in from the quarter's centre.
            Vector3 inward = -quarter.position;
            inward.y = 0f;
            inward.Normalize();
            Vector3 foot = ChallengeKit.Walkable(quarter.position + inward * 14f, 12f);
            Quaternion facing = Quaternion.LookRotation(inward);
            _threshold = foot + inward * 1.6f;
            _door = ChallengeKit.Prop(holder, this, Door, foot + inward * 0.9f + Vector3.up * 1.2f, "Catacomb Door");
            Color stone = new Color(0.32f, 0.3f, 0.33f);
            GameObject back = ChallengeKit.Shape(_door.transform, PrimitiveType.Cube, stone, foot + Vector3.up * 1.6f - inward * 0.6f, new Vector3(4.2f, 3.4f, 1.2f), 0f, true);
            back.transform.rotation = facing;
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject post = ChallengeKit.Shape(_door.transform, PrimitiveType.Cube, stone, foot + facing * new Vector3(1.6f * side, 1.6f, 0.3f),
                    new Vector3(0.6f, 3.2f, 0.6f), 0f, true);
                post.transform.rotation = facing;
            }

            GameObject lintel = ChallengeKit.Shape(_door.transform, PrimitiveType.Cube, stone, foot + facing * new Vector3(0f, 3.35f, 0.3f), new Vector3(4.2f, 0.5f, 0.8f));
            lintel.transform.rotation = facing;
            GameObject slab = ChallengeKit.Shape(_door.transform, PrimitiveType.Cube, new Color(0.18f, 0.16f, 0.2f), foot + facing * new Vector3(0f, 1.5f, 0.2f),
                new Vector3(2.6f, 3f, 0.3f));
            slab.transform.rotation = facing;
            _slab = slab.transform;
            _slabShut = _slab.position;
            ChallengeKit.Glow(_door.transform, foot + inward * 1.5f + Vector3.up * 2.2f, Shade, 7f, 1f);

            _obol = ChallengeKit.Prop(holder, this, Obol, foot, "Obol");
            ChallengeKit.Shape(_obol.transform, PrimitiveType.Cylinder, Silver, foot + Vector3.up * 0.15f, new Vector3(0.35f, 0.03f, 0.35f), 1.5f)
                .transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
            ChallengeKit.Glow(_obol.transform, foot + Vector3.up * 0.8f, Shade, 6f, 1.6f);
            _obol.Beacon.SetHeight(34f);
            _obol.Beacon.SeenWithin = 220f;
            _obol.gameObject.SetActive(false);
            _obolSeed = 0;
        }

        protected override void Draw(ChallengeSync s)
        {
            bool open = s.State == ChallengeStatus.Ready || s.State == ChallengeStatus.Active;
            int seed = open ? s.Seed : 0;
            if (seed != _obolSeed)
            {
                _obolSeed = seed;
                if (seed != 0)
                {
                    _obol.transform.position = ObolSpot(seed);
                    // The map and compass say where to look: the coin lies within about 45 m of this mark.
                    System.Random jitter = new System.Random(seed + 7);
                    Vector3 mark = _obol.transform.position + new Vector3((float)jitter.NextDouble() * 60f - 30f, 0f, (float)jitter.NextDouble() * 60f - 30f);
                    SurvivalGame.UI.MapMarkers.Set("obol", mark, "The ferryman's coin (somewhere near)", Shade);
                }
            }

            _obol.gameObject.SetActive(open && s.Holder == 0);
            if (!(open && s.Holder == 0))
            {
                SurvivalGame.UI.MapMarkers.Remove("obol");
            }
            Vector3 want = s.State == ChallengeStatus.Won ? _slabShut + Vector3.down * 3.2f : _slabShut;
            _slab.position = Vector3.MoveTowards(_slab.position, want, 1.5f * Time.deltaTime);
        }

        // Where the coin lies this match: somewhere in the city streets, the same on every computer.
        private static Vector3 ObolSpot(int seed)
        {
            System.Random random = new System.Random(seed);
            // Near one of the four main avenues (0, 90, 180, 270 degrees), never in a district: the districts sit at
            // 45, 135, 225 and 315 degrees and each holds a challenge of its own.
            float angle = random.Next(4) * 90f + ((float)random.NextDouble() * 2f - 1f) * 25f;
            float radius = 170f + (float)random.NextDouble() * 170f;
            Vector3 guess = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            return ChallengeKit.Walkable(guess + Vector3.up * 5f, 25f) + Vector3.up * 0.1f;
        }

        public override bool CanUse(int prop)
        {
            ChallengeSync s = State;
            return base.CanUse(prop) && (prop == Door || s.Holder == 0);
        }

        public override bool IsAvailableTo(int prop, PlayerIdentity player)
        {
            return prop == Obol || IsHolder(State, player);
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            if (prop == Obol)
            {
                return "Take the obol (the ferryman's fee)";
            }

            return IsHolder(State, player) ? "Pay the obol: open the catacombs" : "A sealed door. A slot for a coin is carved in it.";
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            if (prop == Obol)
            {
                if (s.Holder != 0)
                {
                    return false;
                }

                s.Holder = player.NetworkObjectId;
                s.State = ChallengeStatus.Active;
                Tell(player, "The obol is cold in your hand. Take it to the catacomb door in the Potters' Quarter.");
                return true;
            }

            if (!IsHolder(s, player))
            {
                return false;
            }

            Manager.ServerWin(Index);
            return true;
        }

        public override bool ShowsCarried(ChallengeSync s, out Color color)
        {
            color = Shade;
            return s.State == ChallengeStatus.Active;
        }

        public override void PlaySignal(Vector3 reward)
        {
            SignalEffects.Mist(_threshold, new Color(Shade.r, Shade.g, Shade.b, 0.35f), 60f);
            MagicVisuals.Pillar(_threshold, Shade, 60f, 3f, 30f);
            SynthSounds.PlayAt(SynthSounds.Wail, _threshold, 1f, true);
        }
    }
}
