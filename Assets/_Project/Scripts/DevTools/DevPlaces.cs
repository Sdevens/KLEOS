using System.Collections.Generic;
using SurvivalGame.Magic;
using SurvivalGame.Trials;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.DevTools
{
    /// <summary>
    /// Every named place a tester may want to jump to, collected from what is loaded right now: towns, city districts,
    /// sights, hidden grottos, shrine spots, god challenges, armories, the Magic Source, the city gates and colosseum
    /// tunnels (mouth, inside, hidden hall), the merchants and the colosseum. Places in a scene that is not loaded
    /// (the City during Trial 1) are simply missing.
    /// </summary>
    public static class DevPlaces
    {
        public const string Towns = "Towns";
        public const string Districts = "Districts";
        public const string Sights = "Sights";
        public const string Secrets = "Grottos";
        public const string Shrines = "Shrines";
        public const string Challenges = "Challenges";
        public const string Gates = "Gates and tunnels";
        public const string Merchants = "Merchants";
        public const string Arena = "Colosseum";
        public const string Other = "Other";

        public static readonly string[] GroupOrder = { Towns, Districts, Sights, Challenges, Gates, Merchants, Arena, Shrines, Secrets, Other };

        public static List<DevPlace> Collect()
        {
            List<DevPlace> places = new List<DevPlace>();
            int secret = 0;
            foreach (Landmark landmark in Landmark.All)
            {
                if (landmark == null)
                {
                    continue;
                }

                string group = landmark.Kind == LandmarkKind.Town ? Towns
                    : landmark.Kind == LandmarkKind.District ? Districts
                    : landmark.Kind == LandmarkKind.Sight ? Sights : Secrets;
                string name = landmark.Kind == LandmarkKind.Secret
                    ? $"Grotto {++secret} ({ChallengeKit.Compass(landmark.transform.position)})"
                    : landmark.DisplayName;
                places.Add(new DevPlace(group, name, landmark.transform.position, FacingMiddle(landmark.transform.position)));
            }

            foreach (ShrineSpot shrine in ShrineSpot.All)
            {
                if (shrine != null)
                {
                    places.Add(new DevPlace(Shrines, $"{shrine.God} shrine", shrine.transform.position, 0f));
                }
            }

            ChallengeManager challenges = ChallengeManager.Instance;
            if (challenges != null)
            {
                foreach (GodChallenge challenge in challenges.Challenges)
                {
                    if (challenge.IsBuilt)
                    {
                        places.Add(new DevPlace(Challenges, $"{challenge.God} (Trial {challenge.Trial})", challenge.DevSpot, 0f));
                    }
                }
            }

            foreach (Tunnel tunnel in Tunnel.All)
            {
                if (tunnel == null)
                {
                    continue;
                }

                string side = ChallengeKit.Compass(tunnel.MouthPoint);
                string kind = tunnel.Group == TunnelGroup.CityWall ? "City gate" : "Colosseum tunnel";
                float yaw = tunnel.transform.eulerAngles.y;
                places.Add(new DevPlace(Gates, $"{kind} {side}: outside", tunnel.transform.TransformPoint(0f, 0f, -7f), yaw));
                places.Add(new DevPlace(Gates, $"{kind} {side}: inside the entrance", tunnel.transform.TransformPoint(0f, 0f, 9f), yaw, true));
                places.Add(new DevPlace(Gates, $"{kind} {side}: far side", tunnel.ExitOutside, yaw));
                places.Add(new DevPlace(Merchants, $"Black market {tunnel.MarketNumber}, {side}", MerchantSpot(tunnel), yaw + 180f, true));
            }

            int armory = 0;
            foreach (Armory each in Armory.All)
            {
                if (each != null)
                {
                    places.Add(new DevPlace(Other, $"Armory {++armory} ({ChallengeKit.Compass(each.transform.position)})", each.transform.position, 0f));
                }
            }

            foreach (MagicSource source in MagicSource.All)
            {
                if (source != null)
                {
                    places.Add(new DevPlace(Other, "Magic Source", source.transform.position + Vector3.forward * 4f, 180f));
                }
            }

            places.Add(new DevPlace(Arena, "Colosseum arena (middle)", Vector3.zero, 0f));
            places.Add(new DevPlace(Arena, "Colosseum arena (edge, north)", new Vector3(0f, 0f, 62f), 180f));
            places.Add(new DevPlace(Other, "Island edge (south)", new Vector3(0f, 0f, -575f), 0f));
            return places;
        }

        /// <summary>Where to stand to trade with this tunnel's merchant (right in front of the stall).</summary>
        public static Vector3 MerchantSpot(Tunnel tunnel)
        {
            return tunnel.StallTransform.position - Vector3.up * 0.9f;
        }

        /// <summary>Finds the first place whose name contains the text (case ignored), optionally only in one group.</summary>
        public static bool TryFind(string text, out DevPlace place, string group = null)
        {
            foreach (DevPlace each in Collect())
            {
                if ((group == null || each.Group == group) &&
                    each.Name.IndexOf(text, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    place = each;
                    return true;
                }
            }

            place = default;
            return false;
        }

        private static float FacingMiddle(Vector3 point)
        {
            return Mathf.Atan2(-point.x, -point.z) * Mathf.Rad2Deg;
        }
    }
}
