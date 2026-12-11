using System.Collections.Generic;
using SurvivalGame.Player;
using SurvivalGame.UI;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Demeter, Sitaria (Trial 1): draw water at the village well and carry it, one jug at a time, to 3 dying trees in
    /// the Old Orchard. Each tree you water turns green again. Signal: the whole orchard bursts into bloom.
    /// State: bits 0-2 trees revived, Holder carries water (A = 1).
    /// </summary>
    public class OrchardChallenge : GodChallenge
    {
        private const int TreeCount = 3;
        private const int Well = 3;
        private static readonly Color Water = new Color(0.3f, 0.6f, 1f);
        private static readonly Color Withered = new Color(0.45f, 0.33f, 0.18f);
        private static readonly Color Revived = new Color(0.35f, 0.7f, 0.25f);
        private static readonly Color Blossom = new Color(1f, 0.72f, 0.85f);

        private readonly ChallengeProp[] _trees = new ChallengeProp[TreeCount];
        private readonly GameObject[] _crowns = new GameObject[TreeCount];
        private readonly WitherCue[] _cues = new WitherCue[TreeCount];
        private ChallengeProp _well;
        private Transform _holder;
        private readonly List<Vector3> _orchardCrowns = new List<Vector3>();
        private Vector3 _reward;
        private bool _bloomed;

        public override God God => God.Demeter;
        public override int Trial => 1;
        public override string Title => "The Old Orchard of Sitaria";
        public override string Hint => "draw water at the well and carry it to the 3 dying trees in the orchard.";
        public override string SignalText => "The Old Orchard of Sitaria bursts into bloom: someone has won Demeter's sigil";
        public override bool BotFriendly => true;
        public override Vector3 RewardPoint => _reward;

        protected override Transform FindAnchor()
        {
            return ChallengeKit.Find("Outskirts", "Village Yard", "Well");
        }

        protected override void Build(Transform holder, Transform well)
        {
            _holder = holder;
            Transform altar = ChallengeKit.Find("Outskirts", "Threshing Floor", "Demeter's Altar");
            _reward = altar != null ? altar.position + Vector3.up * (altar.lossyScale.y * 0.5f + 0.2f) : well.position;

            _well = ChallengeKit.Prop(holder, this, Well, well.position + Vector3.up * 0.6f, "Well Bucket");
            ChallengeKit.Shape(_well.transform, PrimitiveType.Cylinder, new Color(0.4f, 0.28f, 0.15f), well.position + Vector3.up * 1.1f,
                new Vector3(0.45f, 0.25f, 0.45f));

            // The orchard's middle and size, from its trees (the dying trees go just outside it).
            Transform orchard = ChallengeKit.Find("Outskirts", "Old Orchard", null);
            if (orchard != null)
            {
                foreach (Transform child in orchard)
                {
                    if (child.name == "Crown" || child.name == "Trunk" || child.name == "Dead Tree")
                    {
                        _orchardCrowns.Add(child.position);
                    }
                }
            }

            Vector3 middle = well.position;
            float reach = 24f;
            if (_orchardCrowns.Count > 0)
            {
                middle = Vector3.zero;
                foreach (Vector3 point in _orchardCrowns)
                {
                    middle += point;
                }

                middle /= _orchardCrowns.Count;
                reach = 0f;
                foreach (Vector3 point in _orchardCrowns)
                {
                    reach = Mathf.Max(reach, Vector2.Distance(new Vector2(point.x, point.z), new Vector2(middle.x, middle.z)));
                }
            }

            List<float> angles = PickEdgeAngles(middle, reach + 8f);
            for (int i = 0; i < TreeCount; i++)
            {
                Vector3 outward = Quaternion.Euler(0f, angles[i], 0f) * Vector3.forward;
                Vector3 spot = middle + outward * (reach + 8f);
                BuildRockTree(holder, i, spot, outward);
            }
        }

        // Three directions round the grove with gentle, clear ground, as far apart as they can be.
        private static List<float> PickEdgeAngles(Vector3 middle, float distance)
        {
            List<KeyValuePair<float, float>> scored = new List<KeyValuePair<float, float>>();
            for (int step = 0; step < 24; step++)
            {
                float angle = step * 15f;
                Vector3 outward = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                Vector3 spot = middle + outward * distance;
                float here = GroundHeight(spot);
                float slope = Mathf.Abs(GroundHeight(spot + outward * 3f) - here) + Mathf.Abs(GroundHeight(spot - outward * 3f) - here) +
                              Mathf.Abs(GroundHeight(spot + Vector3.Cross(Vector3.up, outward) * 3f) - here);
                bool blocked = HasNonTerrain(spot, here);
                scored.Add(new KeyValuePair<float, float>(angle, blocked ? 999f : slope));
            }

            scored.Sort((x, y) => x.Value.CompareTo(y.Value));
            List<float> chosen = new List<float>();
            foreach (KeyValuePair<float, float> candidate in scored)
            {
                bool apart = true;
                foreach (float other in chosen)
                {
                    if (Mathf.Abs(Mathf.DeltaAngle(candidate.Key, other)) < 70f)
                    {
                        apart = false;
                    }
                }

                if (apart)
                {
                    chosen.Add(candidate.Key);
                    if (chosen.Count == TreeCount)
                    {
                        break;
                    }
                }
            }

            for (int i = chosen.Count; i < TreeCount; i++)
            {
                chosen.Add(i * 120f);
            }

            return chosen;
        }

        private static bool HasNonTerrain(Vector3 spot, float groundY)
        {
            foreach (Collider hit in Physics.OverlapBox(new Vector3(spot.x, groundY + 2f, spot.z), new Vector3(3f, 1.6f, 3f), Quaternion.identity, ~0,
                         QueryTriggerInteraction.Ignore))
            {
                if (!(hit is TerrainCollider))
                {
                    return true;
                }
            }

            return false;
        }

        // The terrain's height at a point (the trees above it are not in the way).
        private static float GroundHeight(Vector3 point)
        {
            Terrain terrain = Terrain.activeTerrain;
            return terrain != null ? terrain.SampleHeight(point) + terrain.transform.position.y : point.y;
        }

        // A dying tree on a two-step rock: the first rock is about a meter high, the second a meter higher, so reaching
        // the tree takes one or two small jumps from the grove side.
        private void BuildRockTree(Transform holder, int index, Vector3 spot, Vector3 outward)
        {
            float ground = GroundHeight(spot);
            Quaternion facing = Quaternion.LookRotation(outward, Vector3.up);
            Color rock = new Color(0.46f, 0.43f, 0.38f);
            Color rockDark = new Color(0.4f, 0.38f, 0.34f);

            // Tall boxes sunk into the ground, so a slope never leaves a gap under them.
            GameObject low = ChallengeKit.Shape(holder, PrimitiveType.Cube, rock, new Vector3(spot.x, ground - 0.5f + 0.9f * 0.5f, spot.z),
                new Vector3(3.6f, 2.0f, 3.2f), 0f, true);
            low.transform.rotation = facing;
            low.name = "Orchard Rock Low";
            Vector3 upperAt = spot + outward * 0.8f;
            GameObject high = ChallengeKit.Shape(holder, PrimitiveType.Cube, rockDark, new Vector3(upperAt.x, ground + 0.8f, upperAt.z),
                new Vector3(2.8f, 2.0f, 2.6f), 0f, true);
            high.transform.rotation = facing;
            high.name = "Orchard Rock High";

            // Tops: low rock at about ground + 0.95, high rock at ground + 1.8 (centre + half of 2.0).
            float top = high.transform.position.y + 1.0f;
            Vector3 root = new Vector3(upperAt.x, top, upperAt.z);
            _trees[index] = ChallengeKit.Prop(holder, this, index, root + Vector3.up * 0.8f, "Dying Tree");
            ChallengeKit.Shape(_trees[index].transform, PrimitiveType.Cylinder, new Color(0.35f, 0.25f, 0.15f),
                root + Vector3.up * 1.4f, new Vector3(0.55f, 1.4f, 0.55f));
            _crowns[index] = ChallengeKit.Shape(_trees[index].transform, PrimitiveType.Sphere, Withered, root + Vector3.up * 3.3f,
                new Vector3(4.4f, 3.2f, 4.4f));
            WitherCue cue = _trees[index].gameObject.AddComponent<WitherCue>();
            cue.Init(root + Vector3.up * 3.3f);
            _cues[index] = cue;
        }

        protected override void Draw(ChallengeSync s)
        {
            for (int i = 0; i < TreeCount; i++)
            {
                bool alive = s.Has(i) || s.State == ChallengeStatus.Won;
                Color want = alive ? Revived : Withered;
                if (_cues[i] != null)
                {
                    _cues[i].Withered = !alive;
                }

                Renderer renderer = _crowns[i].GetComponent<Renderer>();
                if (renderer.sharedMaterial.color != want)
                {
                    ChallengeKit.Recolor(_crowns[i], want);
                }
            }

            // While you carry the water, the trees still dying show faintly on the map and compass.
            NetworkManager network = NetworkManager.Singleton;
            NetworkObject mine = network != null && network.LocalClient != null ? network.LocalClient.PlayerObject : null;
            bool carrying = mine != null && s.Holder != 0 && s.Holder == mine.NetworkObjectId && s.State != ChallengeStatus.Won;
            for (int i = 0; i < TreeCount; i++)
            {
                string key = "orchard:" + i;
                if (carrying && !s.Has(i) && _trees[i] != null)
                {
                    MapMarkers.Set(key, _trees[i].transform.position, "Dying tree", new Color(0.85f, 0.65f, 0.3f));
                }
                else
                {
                    MapMarkers.Remove(key);
                }
            }

            if (s.State != ChallengeStatus.Won && _bloomed)
            {
                _bloomed = false;
                Transform bloom = _holder.Find("Bloom");
                if (bloom != null)
                {
                    Object.Destroy(bloom.gameObject);
                }
            }
        }

        public override bool CanUse(int prop)
        {
            ChallengeSync s = State;
            return base.CanUse(prop) && (prop == Well || !s.Has(prop));
        }

        public override bool IsAvailableTo(int prop, PlayerIdentity player)
        {
            ChallengeSync s = State;
            return prop == Well ? s.Holder == 0 : IsHolder(s, player);
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            ChallengeSync s = State;
            if (prop == Well)
            {
                return s.Holder == 0 ? "Draw water" : IsHolder(s, player) ? "You carry water" : "Someone is carrying the water";
            }

            return IsHolder(s, player) ? "Water the dying tree" : "A dying tree (bring water from the well)";
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            if (prop == Well)
            {
                if (s.Holder != 0)
                {
                    return false;
                }

                s.Holder = player.NetworkObjectId;
                s.A = 1f;
                Tell(player, "Water drawn. Carry it to a dying tree in the orchard.");
                return true;
            }

            if (!IsHolder(s, player) || s.Has(prop))
            {
                return false;
            }

            s.SetBit(prop, true);
            s.Holder = 0;
            s.A = 0f;
            s.Progress++;
            Manager.ServerEffect(Index, 0, _trees[prop].transform.position + Vector3.up * 1.5f);
            if (s.Progress >= TreeCount)
            {
                Manager.ServerWin(Index);
            }
            else
            {
                Tell(player, $"The tree drinks. {s.Progress} of {TreeCount} revived.");
            }

            return true;
        }

        public override void OnHolderLost(ref ChallengeSync s)
        {
            s.A = 0f;
            base.OnHolderLost(ref s);
        }

        public override bool ShowsCarried(ChallengeSync s, out Color color)
        {
            color = Water;
            return s.A > 0f;
        }

        public override void PlayEffect(int kind, Vector3 point)
        {
            MagicVisuals.Burst(point, Water, 2f);
            MagicVisuals.Burst(point + Vector3.up * 1.5f, Revived, 3f);
            SynthSounds.PlayAt(SynthSounds.Splash, point, 0.7f);
        }

        public override void PlaySignal(Vector3 reward)
        {
            if (_holder == null)
            {
                return;
            }

            // Every crown in the orchard (and the three trees) covered in blossom for the rest of the match.
            _bloomed = true;
            Transform bloom = new GameObject("Bloom").transform;
            bloom.SetParent(_holder, false);
            foreach (Vector3 crown in _orchardCrowns)
            {
                ChallengeKit.Shape(bloom, PrimitiveType.Sphere, Blossom, crown + Vector3.up * 0.4f, new Vector3(3.9f, 2.6f, 3.9f), 0.6f);
                MagicVisuals.Burst(crown + Vector3.up, Blossom, 3f);
            }

            foreach (ChallengeProp tree in _trees)
            {
                ChallengeKit.Shape(bloom, PrimitiveType.Sphere, Blossom, tree.transform.position + Vector3.up * 2.8f,
                    new Vector3(3.5f, 2.4f, 3.5f), 0.6f);
            }

            Vector3 middle = _trees[0].transform.position;
            MagicVisuals.Pillar(middle, Blossom, 60f, 6f, 60f);
            SynthSounds.PlayAt(SynthSounds.Chime, middle, 1f, true);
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
                for (int i = 0; i < TreeCount; i++)
                {
                    if (!s.Has(i))
                    {
                        use = _trees[i];
                        walkTo = use.transform.position;
                        return true;
                    }
                }

                return false;
            }

            if (s.Holder != 0)
            {
                return false;
            }

            use = _well;
            walkTo = _well.transform.position;
            return true;
        }
    }
}
