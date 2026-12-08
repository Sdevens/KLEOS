using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Geometry helper: the closest distance between two straight lines of limited length
    /// (a sword blade and the middle of a body).
    /// </summary>
    public static class SegmentMath
    {
        private const float Epsilon = 0.00001f;

        /// <summary>Squared distance between segment a1-a2 and segment b1-b2.</summary>
        public static float SqrDistance(Vector3 a1, Vector3 a2, Vector3 b1, Vector3 b2)
        {
            Vector3 a = a2 - a1;
            Vector3 b = b2 - b1;
            Vector3 offset = a1 - b1;
            float aa = Vector3.Dot(a, a);
            float bb = Vector3.Dot(b, b);
            float ab = Vector3.Dot(a, b);
            float aOffset = Vector3.Dot(a, offset);
            float bOffset = Vector3.Dot(b, offset);

            // s and t are how far along each segment (0 to 1) the closest points are.
            float denominator = aa * bb - ab * ab;
            float s = denominator > Epsilon
                ? Mathf.Clamp01((ab * bOffset - aOffset * bb) / denominator)
                : 0f;
            float t = bb > Epsilon ? Mathf.Clamp01((ab * s + bOffset) / bb) : 0f;
            s = aa > Epsilon ? Mathf.Clamp01((ab * t - aOffset) / aa) : 0f;

            return (offset + a * s - b * t).sqrMagnitude;
        }
    }
}
