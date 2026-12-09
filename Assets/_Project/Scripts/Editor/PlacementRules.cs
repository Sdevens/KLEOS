#if UNITY_EDITOR
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// The one list of rules for where things may stand on the island. The builders ask these before they
    /// place anything and <see cref="WorldAudit"/> checks the finished scenes against the very same numbers,
    /// so a structure outside the playable area, on a cliff slope, or floating cannot be built by accident.
    /// All distances are meters from the middle of the island.
    /// </summary>
    public static class PlacementRules
    {
        /// <summary>The invisible wall that stops anyone reaching the drop (IslandBuilder.EdgeWallRadius).</summary>
        public const float EdgeWall = 603f;

        /// <summary>Nothing (including its whole footprint) may reach past this.</summary>
        public const float PlayableRadius = 586f;

        /// <summary>Nothing in the Outskirts may come closer to the middle than this: it is the city wall's outer face.</summary>
        public const float OutskirtsInner = 412f;

        /// <summary>City buildings keep between these radii: clear of the colosseum wall and of the city wall's inner face.</summary>
        public const float CityInnerLimit = 140f;
        public const float CityOuterLimit = 372f;

        /// <summary>Ground lower than this is beach or sea, higher than this is a mountain top: no building there.</summary>
        public const float LowestGround = -35f;
        public const float HighestGround = 40f;

        /// <summary>The steepest ground (degrees) a walker can use and the navmesh covers.</summary>
        public const float WalkableSlope = 40f;

        /// <summary>The ground under a whole footprint may be this many degrees steeper than at its middle.</summary>
        public const float FootprintSlopeExtra = 10f;

        /// <summary>How far the ground may rise and fall under one building, in meters.</summary>
        public const float MaxFootprintRelief = 4f;

        /// <summary>A structure may not hang this far above the ground it stands on.</summary>
        public const float MaxFloat = 0.6f;

        /// <summary>The four main avenues (gatehouse approaches) are kept clear this wide.</summary>
        public const float AvenueClearHalfWidth = 60f;

        /// <summary>
        /// True if every point of a round footprint (a disc of this radius) is in the playable ring and the ground
        /// there is fit to build on: not too high, low or steep, and not rising too much from one side to the other.
        /// </summary>
        public static bool FootprintOk(Vector3 center, float radius, float maxSlope, float maxRelief, out string why)
        {
            float low = float.MaxValue, high = float.MinValue;
            float steepest = 0f;
            for (int ring = 0; ring <= 2; ring++)
            {
                int count = ring == 0 ? 1 : 8;
                for (int i = 0; i < count; i++)
                {
                    float angle = i * Mathf.PI * 2f / count;
                    Vector3 p = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (radius * ring * 0.5f);
                    float r = new Vector2(p.x, p.z).magnitude;
                    if (r > PlayableRadius || r < OutskirtsInner)
                    {
                        why = $"footprint reaches r={r:0} (allowed {OutskirtsInner:0} to {PlayableRadius:0})";
                        return false;
                    }

                    float h = IslandContentBuilder.Ground(p);
                    if (h < LowestGround || h > HighestGround)
                    {
                        why = $"ground height {h:0} outside {LowestGround:0} to {HighestGround:0}";
                        return false;
                    }

                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                    steepest = Mathf.Max(steepest, IslandContentBuilder.Slope(p));
                }
            }

            if (steepest > maxSlope)
            {
                why = $"slope {steepest:0} degrees (allowed {maxSlope:0})";
                return false;
            }

            if (high - low > maxRelief)
            {
                why = $"ground rises {high - low:0.0} m under the footprint (allowed {maxRelief:0.0})";
                return false;
            }

            why = null;
            return true;
        }

        /// <summary>True if a point is in the playable ring (not past the cliffs' edge wall).</summary>
        public static bool InPlayableRing(Vector3 p, float margin = 0f)
        {
            float r = new Vector2(p.x, p.z).magnitude;
            return r <= PlayableRadius - margin;
        }
    }
}
#endif
