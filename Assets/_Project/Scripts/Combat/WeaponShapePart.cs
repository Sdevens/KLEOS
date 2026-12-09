using System;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// One gray-box piece of a weapon or armor model: a cube, cylinder, capsule or sphere. A
    /// model is a list of these. Real models can replace the whole list later without code changes.
    /// </summary>
    [Serializable]
    public struct WeaponShapePart
    {
        [Tooltip("Cube, cylinder, capsule or sphere. Cylinders and capsules stand along Y, so turn them 90 on X to lie along the blade.")]
        public PrimitiveType Shape;

        [Tooltip("Relative to the grip: x right, y up, z along the blade.")]
        public Vector3 Position;

        [Tooltip("Rotation in degrees.")]
        public Vector3 Euler;

        public Vector3 Scale;

        public Color Color;

        [Tooltip("The part that glows while charging a heavy attack.")]
        public bool IsBlade;
    }
}
