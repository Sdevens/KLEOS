using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// Helpers for the mobs' stand-in body: the CC0 Universal Animation Library mannequin (<see cref="ModelPath"/>), which
    /// <see cref="MobLook"/> dresses as Spartoi, Hoplites, Harpies, Minotaurs and Satyrs. Players are beans
    /// (<c>Characters/</c>) and no longer use it. Bone lookup, clip lookup, layer setting and a two-bone reach.
    /// </summary>
    public static class MannequinTools
    {
        public const string ModelPath = "Characters/StandIn/UAL1_Standard";

        /// <summary>Whether mobs get the skinned stand-in body (false keeps the gray boxes). Looks only.</summary>
        public static bool Enabled = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Enabled = true;
        }

        public static AnimationClip Clip(AnimationClip[] clips, string wanted)
        {
            foreach (AnimationClip clip in clips)
            {
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if ((bar >= 0 ? name.Substring(bar + 1) : name) == wanted)
                {
                    return clip;
                }
            }

            return null;
        }

        /// <summary>
        /// Two-bone reach: turns <paramref name="upper"/> and <paramref name="lower"/> so <paramref name="end"/> lands on
        /// the target (or as close as the limb reaches), bending toward <paramref name="hint"/>.
        /// </summary>
        public static void Solve(Transform upper, Transform lower, Transform end, Vector3 target, Vector3 hint)
        {
            Vector3 a = upper.position;
            float upperLength = Vector3.Distance(a, lower.position);
            float lowerLength = Vector3.Distance(lower.position, end.position);
            Vector3 toTarget = target - a;
            float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f,
                upperLength + lowerLength - 0.001f);
            Vector3 direction = toTarget.sqrMagnitude > 1e-8f ? toTarget.normalized : upper.forward;

            Vector3 bend = Vector3.ProjectOnPlane(hint - a, direction);
            if (bend.sqrMagnitude < 1e-6f)
            {
                bend = Vector3.ProjectOnPlane(lower.position - a, direction);
            }

            if (bend.sqrMagnitude < 1e-6f)
            {
                bend = Vector3.Cross(direction, Vector3.right);
            }

            bend.Normalize();
            float cosine = Mathf.Clamp((upperLength * upperLength + distance * distance - lowerLength * lowerLength) /
                                       (2f * upperLength * distance), -1f, 1f);
            float sine = Mathf.Sqrt(1f - cosine * cosine);
            Vector3 middle = a + direction * (upperLength * cosine) + bend * (upperLength * sine);
            upper.rotation = Quaternion.FromToRotation(lower.position - a, middle - a) * upper.rotation;
            Vector3 reach = a + direction * distance;
            lower.rotation = Quaternion.FromToRotation(end.position - lower.position, reach - lower.position) * lower.rotation;
        }

        public static Transform FindIn(Transform parent, string bone)
        {
            if (parent.name == bone)
            {
                return parent;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindIn(parent.GetChild(i), bone);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        public static void SetLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int i = 0; i < root.childCount; i++)
            {
                SetLayer(root.GetChild(i), layer);
            }
        }
    }
}
