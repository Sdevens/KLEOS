using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Hip and knee angles through one stride for walking, running and sprinting, taken from human gait
    /// measurements (sagittal joint angles) and fitted to the proxy body's short legs. 12 keys per cycle; the cycle
    /// starts with the foot touching down. Hip: positive swings the thigh forward of vertical. Knee: positive folds
    /// the shin back.
    /// <para>
    /// What makes it read as running and not as legs trailing behind: the thigh spends most of the cycle in front of
    /// the hip (forward swing up to 40 to 65 degrees, back only 12 to 16), the foot touches down just ahead of the
    /// hip with the knee a little bent, and the knee folds right after toe-off so the heel comes up under the body.
    /// Stance is about 60% of the cycle walking, 38% running and 30% sprinting.
    /// </para>
    /// </summary>
    public static class StrideCurves
    {
        private const int Keys = 12;

        private static readonly float[] WalkHip = { 24f, 21f, 15f, 9f, 3f, -4f, -10f, -12f, -4f, 10f, 22f, 26f };
        private static readonly float[] WalkKnee = { 4f, 14f, 16f, 8f, 5f, 5f, 10f, 25f, 50f, 58f, 35f, 10f };

        private static readonly float[] RunHip = { 26f, 18f, 8f, -2f, -10f, -13f, -6f, 10f, 28f, 40f, 42f, 34f };
        private static readonly float[] RunKnee = { 22f, 34f, 30f, 20f, 16f, 30f, 72f, 98f, 92f, 65f, 38f, 24f };

        private static readonly float[] SprintHip = { 30f, 18f, 4f, -10f, -16f, -8f, 14f, 40f, 58f, 64f, 54f, 40f };
        private static readonly float[] SprintKnee = { 26f, 38f, 28f, 22f, 40f, 92f, 125f, 118f, 88f, 55f, 34f, 26f };

        /// <summary>Hip and knee angle at this point of the cycle (0 to 1, wraps) for a gait (1 walk, 2 run, 3 sprint).</summary>
        public static void Sample(float cycle, float gait, out float hip, out float knee)
        {
            cycle = Mathf.Repeat(cycle, 1f);
            float g = Mathf.Clamp(gait, 1f, 3f);
            if (g <= 2f)
            {
                float t = g - 1f;
                hip = Mathf.Lerp(Curve(WalkHip, cycle), Curve(RunHip, cycle), t);
                knee = Mathf.Lerp(Curve(WalkKnee, cycle), Curve(RunKnee, cycle), t);
            }
            else
            {
                float t = g - 2f;
                hip = Mathf.Lerp(Curve(RunHip, cycle), Curve(SprintHip, cycle), t);
                knee = Mathf.Lerp(Curve(RunKnee, cycle), Curve(SprintKnee, cycle), t);
            }
        }

        /// <summary>
        /// Where a hip angle sits in the gait's forward and back range: -1 furthest back, 1 furthest forward. The arms
        /// use it to swing with the opposite leg.
        /// </summary>
        public static float SwingShare(float hip, float gait)
        {
            float g = Mathf.Clamp(gait, 1f, 3f);
            // Ranges of the tables above (min, max).
            Vector2 walk = new Vector2(-12f, 26f);
            Vector2 run = new Vector2(-13f, 42f);
            Vector2 sprint = new Vector2(-16f, 64f);
            Vector2 range = g <= 2f ? Vector2.Lerp(walk, run, g - 1f) : Vector2.Lerp(run, sprint, g - 2f);
            float middle = (range.x + range.y) * 0.5f;
            float half = Mathf.Max(1f, (range.y - range.x) * 0.5f);
            return Mathf.Clamp((hip - middle) / half, -1f, 1f);
        }

        // Smooth loop through the keys (Catmull-Rom).
        private static float Curve(float[] keys, float cycle)
        {
            float x = cycle * Keys;
            int i = Mathf.FloorToInt(x);
            float t = x - i;
            float p0 = keys[(i - 1 + Keys) % Keys];
            float p1 = keys[i % Keys];
            float p2 = keys[(i + 1) % Keys];
            float p3 = keys[(i + 2) % Keys];
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }
    }
}
