using System;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Where the sword is held and where it points, relative to the character's feet.
    /// </summary>
    [Serializable]
    public struct SwordPose
    {
        [Tooltip("Hand position: x right, y up, z forward, in meters.")]
        public Vector3 HandPosition;

        [Tooltip("Blade direction in degrees: x tilts down, y turns right. 0,0,0 points straight ahead.")]
        public Vector3 BladeAngles;

        public SwordPose(Vector3 handPosition, Vector3 bladeAngles)
        {
            HandPosition = handPosition;
            BladeAngles = bladeAngles;
        }

        /// <summary>The same pose on the other side of the body, for the off hand.</summary>
        public SwordPose Mirrored()
        {
            return new SwordPose(
                new Vector3(-HandPosition.x, HandPosition.y, HandPosition.z),
                new Vector3(BladeAngles.x, -BladeAngles.y, -BladeAngles.z));
        }

        public static SwordPose Lerp(SwordPose from, SwordPose to, float t)
        {
            return new SwordPose(
                Vector3.Lerp(from.HandPosition, to.HandPosition, t),
                Vector3.Lerp(from.BladeAngles, to.BladeAngles, t));
        }
    }
}
