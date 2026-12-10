using SurvivalGame.Player;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Apollo, Phoibeion (Trial 1, daytime only): three bronze mirrors on pivots beside the Sun Court. Sunlight falls
    /// on the first mirror; it, and each mirror it reaches, sends the beam on. E turns a mirror 22.5 degrees. A
    /// marble screen hides the altar from the first two mirrors, so the beam must go first mirror, second mirror,
    /// third mirror, then onto the altar. Signal: a beam of light from the Sun Column.
    /// State: A, B, C the mirrors' turns (0 to 15).
    /// The layout (meters, altar at the middle, +x east, +z north): mirror 1 (0, 9), mirror 2 (9, 9), mirror 3 (9, 0),
    /// screen along z = 4 from x = -3 to 6. Solution: 4 (east), 10, 14.
    /// </summary>
    public class MirrorChallenge : GodChallenge
    {
        private const int Mirrors = 3;
        private const int Steps = 16;
        private const float BeamHeight = 1.3f;
        private const float HitWidth = 0.75f;
        private static readonly Vector2[] Layout = { new Vector2(0f, 9f), new Vector2(9f, 9f), new Vector2(9f, 0f) };
        private static readonly int[] Solution = { 4, 10, 14 };
        private static readonly Vector2 ScreenFrom = new Vector2(-3f, 4f);
        private static readonly Vector2 ScreenTo = new Vector2(6f, 4f);
        private static readonly Color Bronze = new Color(0.8f, 0.6f, 0.3f);
        private static readonly Color Sunlight = new Color(1f, 0.9f, 0.45f);

        private readonly ChallengeProp[] _mirrors = new ChallengeProp[Mirrors];
        private readonly Transform[] _faces = new Transform[Mirrors];
        private readonly Vector3[] _beamPoints = new Vector3[6];
        private Vector3 _altar;
        private Vector3 _columnTop;
        private float _nextCheck;

        public override God God => God.Apollo;
        public override int Trial => 1;
        public override string Title => "The Mirrors of Phoibeion";
        public override string Hint => "by day, turn the bronze mirrors (E) so the sunbeam bounces off all three onto the Sun Court altar.";
        public override string SignalText => "A beam of light rises from the Sun Column of Phoibeion: someone has won Apollo's sigil";
        public override Vector3 RewardPoint => _altar + Vector3.up * 0.9f;
        public override Vector3 DevSpot => _altar + new Vector3(4f, 0f, 6f);

        protected override Transform FindAnchor()
        {
            return ChallengeKit.Find("Outskirts", "Sun Court", "Court Altar");
        }

        protected override void Build(Transform holder, Transform altar)
        {
            _altar = altar.position;
            Transform disc = ChallengeKit.Find("Outskirts", "Sun Column", "Sun Disc");
            _columnTop = disc != null ? disc.position : _altar + Vector3.up * 20f;

            // The marble screen that hides the altar from the first two mirrors.
            Vector3 a = Point(ScreenFrom);
            Vector3 b = Point(ScreenTo);
            Vector3 middle = (a + b) * 0.5f;
            GameObject screen = ChallengeKit.Shape(holder, PrimitiveType.Cube, new Color(0.88f, 0.86f, 0.8f), middle + Vector3.up * 1.5f,
                new Vector3((b - a).magnitude, 3f, 0.6f), 0f, true);
            screen.name = "Shade Screen";
            screen.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, b - a));

            for (int i = 0; i < Mirrors; i++)
            {
                Vector3 foot = Point(Layout[i]);
                _mirrors[i] = ChallengeKit.Prop(holder, this, i, foot + Vector3.up * 1f, $"Mirror {i + 1}");
                ChallengeKit.Shape(_mirrors[i].transform, PrimitiveType.Cylinder, new Color(0.5f, 0.48f, 0.45f), foot + Vector3.up * 0.45f,
                    new Vector3(0.7f, 0.45f, 0.7f));
                Transform face = new GameObject("Face").transform;
                face.SetParent(_mirrors[i].transform, false);
                face.position = foot + Vector3.up * BeamHeight;
                GameObject disc1 = ChallengeKit.Shape(face, PrimitiveType.Cylinder, Bronze, face.position, new Vector3(1.2f, 0.04f, 1.2f), 0.4f);
                disc1.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                // A small knob on the front so you can tell which way it faces.
                ChallengeKit.Shape(face, PrimitiveType.Sphere, Sunlight, face.position + Vector3.forward * 0.12f, Vector3.one * 0.18f, 1.5f);
                ChallengeKit.Shape(face, PrimitiveType.Cube, new Color(0.35f, 0.3f, 0.25f), face.position - Vector3.forward * 0.1f + Vector3.down * 0.5f,
                    new Vector3(0.15f, 0.9f, 0.15f));
                _faces[i] = face;
                // Numbered so you can talk about them: a ring of i+1 studs on the base.
                for (int n = 0; n <= i; n++)
                {
                    ChallengeKit.Shape(_mirrors[i].transform, PrimitiveType.Sphere, Sunlight,
                        foot + Vector3.up * 0.95f + Quaternion.Euler(0f, n * 40f, 0f) * Vector3.forward * 0.36f, Vector3.one * 0.12f, 2f);
                }
            }
        }

        // A layout point (meters from the altar) on the ground.
        private Vector3 Point(Vector2 local)
        {
            return ChallengeKit.Ground(_altar + new Vector3(local.x, 2f, local.y), 6f);
        }

        private static Vector3 Facing(float step)
        {
            return Quaternion.Euler(0f, Mathf.Round(step) * (360f / Steps), 0f) * Vector3.forward;
        }

        private static float StepOf(ChallengeSync s, int mirror)
        {
            return mirror == 0 ? s.A : mirror == 1 ? s.B : s.C;
        }

        private static bool SunUp => SkyClock.IsDay && !SkyClock.IsStorm;

        /// <summary>Follows the beam; fills _beamPoints and returns how many points, and whether it reached the altar.</summary>
        private int Trace(ChallengeSync s, out bool reached)
        {
            reached = false;
            int count = 0;
            int current = 0;
            Vector3 p = _faces[0].position;
            Vector3 dir = Facing(StepOf(s, 0));
            _beamPoints[count++] = p;
            for (int bounce = 0; bounce < 4; bounce++)
            {
                float best = 40f;
                int hitMirror = -1;
                bool hitAltar = false;
                for (int j = 0; j < Mirrors; j++)
                {
                    if (j == current)
                    {
                        continue;
                    }

                    Vector3 to = _faces[j].position - p;
                    to.y = 0f;
                    float along = Vector3.Dot(to, dir);
                    if (along > 0.3f && along < best && (to - dir * along).magnitude < HitWidth)
                    {
                        best = along;
                        hitMirror = j;
                    }
                }

                Vector3 toAltar = _altar - p;
                toAltar.y = 0f;
                float altarAlong = Vector3.Dot(toAltar, dir);
                if (current == 2 && altarAlong > 0.3f && altarAlong < best && (toAltar - dir * altarAlong).magnitude < 1f)
                {
                    best = altarAlong;
                    hitAltar = true;
                    hitMirror = -1;
                }

                // The screen stops the beam.
                if (CrossesScreen(p, dir, best, out float screenAt))
                {
                    _beamPoints[count++] = p + dir * screenAt;
                    return count;
                }

                Vector3 end = p + dir * best;
                end.y = p.y;
                _beamPoints[count++] = end;
                if (hitAltar)
                {
                    reached = true;
                    return count;
                }

                if (hitMirror < 0)
                {
                    return count;
                }

                // Only the front of a mirror reflects.
                Vector3 normal = Facing(StepOf(s, hitMirror));
                if (Vector3.Dot(dir, normal) >= -0.05f)
                {
                    return count;
                }

                dir = (dir - 2f * Vector3.Dot(dir, normal) * normal).normalized;
                dir.y = 0f;
                p = _faces[hitMirror].position;
                current = hitMirror;
                if (count >= _beamPoints.Length)
                {
                    return count;
                }
            }

            return count;
        }

        private bool CrossesScreen(Vector3 p, Vector3 dir, float length, out float at)
        {
            at = 0f;
            Vector2 a = new Vector2(p.x - _altar.x, p.z - _altar.z);
            Vector2 d = new Vector2(dir.x, dir.z) * length;
            Vector2 e = ScreenTo - ScreenFrom;
            float denominator = d.x * e.y - d.y * e.x;
            if (Mathf.Abs(denominator) < 0.0001f)
            {
                return false;
            }

            Vector2 diff = ScreenFrom - a;
            float t = (diff.x * e.y - diff.y * e.x) / denominator;
            float u = (diff.x * d.y - diff.y * d.x) / denominator;
            if (t > 0.01f && t < 1f && u >= 0f && u <= 1f)
            {
                at = t * length;
                return true;
            }

            return false;
        }

        protected override void Draw(ChallengeSync s)
        {
            for (int i = 0; i < Mirrors; i++)
            {
                float step = s.State == ChallengeStatus.Won ? Solution[i] : StepOf(s, i);
                Quaternion want = Quaternion.LookRotation(Facing(step));
                _faces[i].rotation = Quaternion.RotateTowards(_faces[i].rotation, want, 240f * Time.deltaTime);
            }

            bool open = s.State == ChallengeStatus.Ready || s.State == ChallengeStatus.Active;
            if (!open || !SunUp)
            {
                return;
            }

            // The sunbeam falls from the sky onto the first mirror, then goes where the mirrors send it.
            Light sun = RenderSettings.sun;
            Vector3 fromSky = sun != null ? -sun.transform.forward : Vector3.up;
            MagicVisuals.Ray(Index * 10, _faces[0].position + fromSky.normalized * 40f, _faces[0].position, Sunlight, 0.35f);
            int count = Trace(s, out bool reached);
            for (int i = 0; i < count - 1; i++)
            {
                MagicVisuals.Ray(Index * 10 + 1 + i, _beamPoints[i], _beamPoints[i + 1], Sunlight, reached ? 0.3f : 0.18f);
            }
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            return SunUp ? $"Turn mirror {prop + 1}" : $"Turn mirror {prop + 1} (the sun is hidden: it only works by day)";
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            float next = Mathf.Repeat(Mathf.Round(StepOf(s, prop)) + 1f, Steps);
            if (prop == 0)
            {
                s.A = next;
            }
            else if (prop == 1)
            {
                s.B = next;
            }
            else
            {
                s.C = next;
            }

            return true;
        }

        public override void OnOpen(ref ChallengeSync s)
        {
            System.Random random = new System.Random(s.Seed);
            s.A = Wrong(random, 0);
            s.B = Wrong(random, 1);
            s.C = Wrong(random, 2);
        }

        private static float Wrong(System.Random random, int mirror)
        {
            int step;
            do
            {
                step = random.Next(Steps);
            }
            while (Mathf.Abs(step - Solution[mirror]) < 2);

            return step;
        }

        public override bool ServerTick(ref ChallengeSync s)
        {
            if (Time.time < _nextCheck || !IsBuilt || !SunUp)
            {
                return false;
            }

            _nextCheck = Time.time + 0.25f;
            Trace(s, out bool reached);
            if (reached)
            {
                Manager.ServerWin(Index);
            }

            return false;
        }

        public override void DevComplete()
        {
            ChallengeSync s = State;
            s.A = Solution[0];
            s.B = Solution[1];
            s.C = Solution[2];
            Manager.ServerWrite(Index, s);
            Manager.ServerWin(Index);
        }

        public override void PlaySignal(Vector3 reward)
        {
            MagicVisuals.Pillar(_columnTop, Sunlight, 140f, 3f, 90f);
            MagicVisuals.Burst(_altar + Vector3.up, Sunlight, 3f);
            SynthSounds.PlayAt(SynthSounds.Chime, _columnTop, 1f, true);
        }
    }
}
