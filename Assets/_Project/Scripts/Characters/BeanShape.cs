using System;
using UnityEngine;

namespace SurvivalGame.Characters
{
    /// <summary>
    /// The bean: one rounded body (a head and torso in one piece, slimmer than a pill, a touch wider at the bottom) and
    /// the maths and meshes built from it. Everything the bean wears (tunic, belt, cape, armor) is a "shell" cut from
    /// the same profile and pushed out by a fixed distance, so nothing can sink into the body or into the layer below:
    /// body 0 cm, clothing 1 to 2 cm, armor 3 cm, cape 5 cm. Heights are in body space: 0 is the bottom of the bean (the
    /// hips), <see cref="Height"/> the top of the head.
    /// </summary>
    public static class BeanShape
    {
        /// <summary>Bottom of the bean to the top of the head, in meters (standing, not squashed).</summary>
        public const float Height = 1.24f;

        /// <summary>Half the width at the widest point, in meters.</summary>
        public const float WidthRadius = 0.30f;

        /// <summary>Half the depth at the widest point, in meters.</summary>
        public const float DepthRadius = 0.26f;

        /// <summary>Hip joint to sole, in meters, standing.</summary>
        public const float LegLength = 0.42f;

        /// <summary>Leg length plus bean: the collider's standing height (<c>PlayerController</c>) is 1.8 m.</summary>
        /// <summary>How much shorter the body is than the first design (1.46 m); used to place armor bands.</summary>
        public const float HeightScale = Height / 1.46f;

        public const float StandingHeight = LegLength + Height;

        private const float BottomRoundness = 3.2f;
        private const float TopRoundness = 2.9f;

        /// <summary>Width of the bean (0 to 1 of the widest) at a share of its height (0 bottom, 1 top).</summary>
        public static float Profile(float t)
        {
            t = Mathf.Clamp01(t);
            float s = t * 2f - 1f;
            float n = s < 0f ? BottomRoundness : TopRoundness;
            float round = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(s), n)), 1f / n);
            // Wider at the bottom than the top, like a pear or a jelly bean.
            return round * (1f - 0.05f * s);
        }

        /// <summary>Half width and half depth of the bean at a body height, plus a push outward.</summary>
        public static Vector2 Radii(float y, float offset = 0f)
        {
            float p = Profile(y / Height);
            return new Vector2(WidthRadius * p + offset, DepthRadius * p + offset);
        }

        /// <summary>A point on (or off) the surface: angle 0 is straight ahead (+z), 90 degrees is to the right (+x).</summary>
        public static Vector3 SurfacePoint(float angleDegrees, float y, float offset = 0f)
        {
            Vector2 r = Radii(y, offset);
            float a = angleDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * r.x, y, Mathf.Cos(a) * r.y);
        }

        /// <summary>The direction straight out of the surface at that angle and height.</summary>
        public static Vector3 SurfaceNormal(float angleDegrees, float y)
        {
            float a = angleDegrees * Mathf.Deg2Rad;
            const float e = 0.01f;
            Vector3 up = SurfacePoint(angleDegrees, Mathf.Min(Height, y + e)) - SurfacePoint(angleDegrees, Mathf.Max(0f, y - e));
            Vector3 around = new Vector3(Mathf.Cos(a) * WidthRadius, 0f, -Mathf.Sin(a) * DepthRadius);
            Vector3 normal = Vector3.Cross(around, up);
            return normal.sqrMagnitude < 1e-8f ? Vector3.forward : normal.normalized;
        }

        /// <summary>The whole bean.</summary>
        public static Mesh BuildBody()
        {
            return Lathe("Bean Body", 0f, Height, 0f, 360f, 0f, 56, 32, null, false, false);
        }

        /// <summary>
        /// A skin over part of the bean, between two heights, <paramref name="offset"/> meters off the surface (the offset
        /// may change with height). An open edge settles back toward the body (<see cref="edgeShare"/> of the offset stays)
        /// so it reads as the rim of a layer, not a floating sheet. Faces outward.
        /// </summary>
        public static Mesh BuildShell(string name, float y0, float y1, Func<float, float> offsetAt, float edgeShare = 0.45f,
            bool blendBottom = true, bool blendTop = true)
        {
            return Lathe(name, y0, y1, 0f, 360f, edgeShare, 14, 32, offsetAt, blendBottom, blendTop);
        }

        /// <summary>A piece of skin over the bean between two angles (a cape on the back), relative to <paramref name="pivot"/>.</summary>
        public static Mesh BuildPatch(string name, float angleFrom, float angleTo, float y0, float y1, Func<float, float> offsetAt,
            Vector3 pivot, float hemCurve = 0f)
        {
            return Lathe(name, y0, y1, angleFrom, angleTo, 1f, 10, 16, offsetAt, false, false, pivot, hemCurve);
        }

        private static Mesh Lathe(string name, float y0, float y1, float angleFrom, float angleTo, float edgeShare, int rows,
            int sides, Func<float, float> offsetAt, bool blendBottom, bool blendTop, Vector3 pivot = default, float hemCurve = 0f)
        {
            if (angleTo == 360f && angleFrom == 0f)
            {
                angleFrom = 0f;
            }
            else if (angleTo < angleFrom)
            {
                angleTo += 360f;
            }

            // The whole body gets rows packed toward the rounded ends.
            bool isBody = offsetAt == null && y0 <= 0f && y1 >= Height;
            Vector3[] vertices = new Vector3[(rows + 1) * (sides + 1)];
            Vector3[] normals = new Vector3[vertices.Length];
            int[] triangles = new int[rows * sides * 6];
            const float rim = 0.045f;

            for (int i = 0; i <= rows; i++)
            {
                float v = i / (float)rows;
                if (isBody)
                {
                    v = 0.5f - 0.5f * Mathf.Cos(v * Mathf.PI);
                }

                float y = Mathf.Lerp(y0, y1, v);
                float offset = offsetAt != null ? offsetAt(y) : 0f;
                if (offsetAt != null)
                {
                    // Edges settle toward the body so the layer has a visible thin lip instead of a gap.
                    float lower = blendBottom ? Mathf.SmoothStep(edgeShare, 1f, Mathf.Clamp01((y - y0) / rim)) : 1f;
                    float upper = blendTop ? Mathf.SmoothStep(edgeShare, 1f, Mathf.Clamp01((y1 - y) / rim)) : 1f;
                    offset *= Mathf.Min(lower, upper);
                }

                for (int j = 0; j <= sides; j++)
                {
                    float angle = Mathf.Lerp(angleFrom, angleTo, j / (float)sides);
                    int index = i * (sides + 1) + j;
                    float edge = j / (float)sides * 2f - 1f;
                    float lifted = y + hemCurve * edge * edge * (1f - v) * (1f - v);
                    vertices[index] = SurfacePoint(angle, y, offset) - pivot + Vector3.up * (lifted - y);
                    Vector3 normal = SurfaceNormal(angle, Mathf.Clamp(y, 0.005f, Height - 0.005f));
                    if (isBody && (i == 0 || i == rows))
                    {
                        normal = i == 0 ? Vector3.down : Vector3.up;
                    }

                    normals[index] = normal;
                }
            }

            int k = 0;
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = i * (sides + 1) + j;
                    int b = a + 1;
                    int c = a + sides + 1;
                    int d = c + 1;
                    triangles[k++] = a;
                    triangles[k++] = b;
                    triangles[k++] = c;
                    triangles[k++] = b;
                    triangles[k++] = d;
                    triangles[k++] = c;
                }
            }

            Mesh mesh = new Mesh { name = name };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
