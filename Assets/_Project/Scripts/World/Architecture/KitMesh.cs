using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// A small mesh builder for the architecture kit: boxes, lathes (turned shapes), prisms and free quads, with a
    /// vertex colour per face (the kit's weathering and shading; materials read it with _VERTEX_ALBEDO, alpha 0 so
    /// nothing sways). Every face is checked against an outward hint, so winding mistakes cannot turn faces inside out.
    /// </summary>
    public sealed class KitMesh
    {
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _n = new List<Vector3>();
        private readonly List<Color> _c = new List<Color>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int> _t = new List<int>();

        public int VertexCount => _v.Count;

        /// <summary>A flat triangle; flipped if its normal points away from <paramref name="outward"/>.</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color color, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, outward) < 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }

            n.Normalize();
            color.a = 0f;
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            _n.Add(n); _n.Add(n); _n.Add(n);
            _c.Add(color); _c.Add(color); _c.Add(color);
            _uv.Add(Vector2.zero); _uv.Add(Vector2.right); _uv.Add(Vector2.one);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
        }

        /// <summary>A flat quad (corners in order round the edge).</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, Vector3 outward)
        {
            Tri(a, b, c, color, outward);
            Tri(a, c, d, color, outward);
        }

        /// <summary>A quad with its own UVs (u across a-d, v up a-b), for textured pieces such as mosaics.</summary>
        public void TexturedQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvSize, Color color, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            bool flip = Vector3.Dot(n, outward) < 0f;
            n = (flip ? -n : n).normalized;
            color.a = 0f;
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int k = 0; k < 4; k++)
            {
                _n.Add(n);
                _c.Add(color);
            }

            _uv.Add(Vector2.zero); _uv.Add(new Vector2(0f, uvSize.y)); _uv.Add(uvSize); _uv.Add(new Vector2(uvSize.x, 0f));
            if (flip)
            {
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 1);
                _t.Add(i); _t.Add(i + 3); _t.Add(i + 2);
            }
            else
            {
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }
        }

        /// <summary>A box: centre, size, rotation. Bottom faces are a touch darker (soft contact shading).</summary>
        public void Box(Vector3 centre, Vector3 size, Quaternion rotation, Color color)
        {
            Vector3 x = rotation * Vector3.right * (size.x * 0.5f);
            Vector3 y = rotation * Vector3.up * (size.y * 0.5f);
            Vector3 z = rotation * Vector3.forward * (size.z * 0.5f);
            Vector3 P(float a, float b, float c) => centre + x * a + y * b + z * c;
            Color dark = color * 0.86f;
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), color, -z);
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), color, z);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), color, -x);
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), color, x);
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), color * 1.04f, y);
            Quad(P(-1, -1, -1), P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), dark, -y);
        }

        /// <summary>
        /// A turned shape round the local up axis: <paramref name="profile"/> is (radius, height) from bottom to top.
        /// Smooth round the axis, faceted along the profile; closed with flat caps where the radius is not zero.
        /// Colour runs from <paramref name="bottom"/> to <paramref name="top"/> with height (grime low down).
        /// </summary>
        public void Lathe(IList<Vector2> profile, int segments, Matrix4x4 transform, Color bottom, Color top, bool caps = true)
        {
            float minY = profile[0].y, maxY = profile[profile.Count - 1].y;
            for (int p = 0; p < profile.Count - 1; p++)
            {
                Vector2 a = profile[p], b = profile[p + 1];
                Vector2 dir = (b - a).normalized;
                Color color = Color.Lerp(bottom, top, Mathf.InverseLerp(minY, maxY, (a.y + b.y) * 0.5f));
                color.a = 0f;
                for (int s = 0; s < segments; s++)
                {
                    float t0 = s * Mathf.PI * 2f / segments, t1 = (s + 1) * Mathf.PI * 2f / segments;
                    Vector3 r0 = new Vector3(Mathf.Cos(t0), 0f, Mathf.Sin(t0));
                    Vector3 r1 = new Vector3(Mathf.Cos(t1), 0f, Mathf.Sin(t1));
                    Vector3 n0 = (r0 * dir.y - Vector3.up * dir.x).normalized;
                    Vector3 n1 = (r1 * dir.y - Vector3.up * dir.x).normalized;
                    Vector3 p00 = r0 * a.x + Vector3.up * a.y, p01 = r0 * b.x + Vector3.up * b.y;
                    Vector3 p10 = r1 * a.x + Vector3.up * a.y, p11 = r1 * b.x + Vector3.up * b.y;
                    SmoothQuad(transform, p00, p01, p11, p10, n0, n0, n1, n1, color);
                }
            }

            if (!caps)
            {
                return;
            }

            if (profile[0].x > 0.001f)
            {
                Disc(transform, profile[0].x, profile[0].y, segments, bottom * 0.9f, false);
            }

            if (profile[profile.Count - 1].x > 0.001f)
            {
                Disc(transform, profile[profile.Count - 1].x, profile[profile.Count - 1].y, segments, top, true);
            }
        }

        private void Disc(Matrix4x4 transform, float radius, float y, int segments, Color color, bool up)
        {
            Vector3 centre = transform.MultiplyPoint3x4(Vector3.up * y);
            Vector3 normal = transform.MultiplyVector(up ? Vector3.up : Vector3.down);
            for (int s = 0; s < segments; s++)
            {
                float t0 = s * Mathf.PI * 2f / segments, t1 = (s + 1) * Mathf.PI * 2f / segments;
                Vector3 a = transform.MultiplyPoint3x4(new Vector3(Mathf.Cos(t0) * radius, y, Mathf.Sin(t0) * radius));
                Vector3 b = transform.MultiplyPoint3x4(new Vector3(Mathf.Cos(t1) * radius, y, Mathf.Sin(t1) * radius));
                Tri(centre, a, b, color, normal);
            }
        }

        private void SmoothQuad(Matrix4x4 m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Color color)
        {
            Vector3 wa = m.MultiplyPoint3x4(a), wb = m.MultiplyPoint3x4(b), wc = m.MultiplyPoint3x4(c), wd = m.MultiplyPoint3x4(d);
            Vector3 ma = m.MultiplyVector(na).normalized, mb = m.MultiplyVector(nb).normalized;
            Vector3 mc = m.MultiplyVector(nc).normalized, md = m.MultiplyVector(nd).normalized;
            Vector3 face = Vector3.Cross(wb - wa, wc - wa);
            bool flip = Vector3.Dot(face, ma + mb + mc + md) < 0f;
            int i = _v.Count;
            _v.Add(wa); _v.Add(wb); _v.Add(wc); _v.Add(wd);
            _n.Add(ma); _n.Add(mb); _n.Add(mc); _n.Add(md);
            for (int k = 0; k < 4; k++)
            {
                _c.Add(color);
                _uv.Add(Vector2.zero);
            }

            if (flip)
            {
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 1);
                _t.Add(i); _t.Add(i + 3); _t.Add(i + 2);
            }
            else
            {
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }
        }

        /// <summary>A triangular prism (a gable): base from left to right, apex above the middle, depth along z.</summary>
        public void Gable(Vector3 left, Vector3 right, Vector3 apex, Vector3 depth, Color color)
        {
            Vector3 inward = depth.normalized;
            Vector3 centre = (left + right + apex) / 3f + depth * 0.5f;
            Tri(left, apex, right, color, -inward);
            Tri(left + depth, apex + depth, right + depth, color, inward);
            Quad(left, apex, apex + depth, left + depth, color, (left + apex) * 0.5f + depth * 0.5f - centre);
            Quad(right, apex, apex + depth, right + depth, color, (right + apex) * 0.5f + depth * 0.5f - centre);
        }

        /// <summary>Appends another mesh's geometry through a transform (used to place cached kit parts).</summary>
        public void Append(KitMesh other, Matrix4x4 transform, Color tint)
        {
            int start = _v.Count;
            for (int i = 0; i < other._v.Count; i++)
            {
                _v.Add(transform.MultiplyPoint3x4(other._v[i]));
                _n.Add(transform.MultiplyVector(other._n[i]).normalized);
                Color c = other._c[i] * tint;
                c.a = 0f;
                _c.Add(c);
                _uv.Add(other._uv[i]);
            }

            bool mirrored = transform.determinant < 0f;
            for (int i = 0; i < other._t.Count; i += 3)
            {
                _t.Add(start + other._t[i]);
                _t.Add(start + (mirrored ? other._t[i + 2] : other._t[i + 1]));
                _t.Add(start + (mirrored ? other._t[i + 1] : other._t[i + 2]));
            }
        }

        public void Clear()
        {
            _v.Clear();
            _n.Clear();
            _c.Clear();
            _uv.Clear();
            _t.Clear();
        }

        public Mesh ToMesh(string name)
        {
            Mesh mesh = new Mesh { name = name };
            if (_v.Count > 65000)
            {
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetColors(_c);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
