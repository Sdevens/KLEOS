using SurvivalGame.Player;
using SurvivalGame.World;
using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Apollo, Phoibeion (Trial 1, daytime, no storm): three bronze mirrors fixed on posts of different heights beside
    /// the Sun Court. They can't be moved, only turned (left and right) and tilted (up and down). By day, Apollo's sun
    /// lens (a gold disc on a tall pole) sends a steady shaft of sunlight onto mirror 1; the beam must go mirror 1 -> mirror 2 -> mirror 3 -> the Sun Court altar. A tall marble screen hides the
    /// altar from mirrors 1 and 2, so the beam has to be sent round it. Reflection is true 3D reflection off each
    /// mirror's face, and walls stop the beam. Signal: a beam of light from the Sun Column.
    ///
    /// Grabbing: E on a mirror's crank (on its post, at hand height) takes hold of it. While held, the mouse turns that mirror instead of the camera
    /// (left and right turn it, up and down tilt it), the character stands still and can't fight, and E lets go. The
    /// holder's own computer turns the mirror at once (so the beam follows the mouse live) and sends the angles to the
    /// host about 15 times a second; everyone else sees them from the shared state.
    ///
    /// State: A, B, C the mirrors' turns (yaw, degrees); D, E, F their tilts (pitch, degrees, up is positive);
    /// Holder the person holding a mirror and Progress which one (1 to 3, 0: none).
    /// </summary>
    public class MirrorChallenge : GodChallenge
    {
        private const int Mirrors = 3;
        private const float MirrorRadius = 0.65f;
        private const float AltarRadius = 0.9f;
        private const float SegmentLength = 70f;
        private const float MinPitch = -60f;
        private const float MaxPitch = 75f;
        private const float TurnPerLook = 0.35f;
        private const float SendEvery = 0.066f;
        private const float HoldReach = 4f;
        private const float ScreenHeight = 6f;
        private const float CrankHeight = 1.05f;
        private const float LensRadius = 0.9f;

        // Layout, meters from the altar: x east, y the face's height above the ground, z north.
        private static readonly Vector3[] Layout = { new Vector3(-2f, 1.3f, 10f), new Vector3(8f, 4.5f, 12f), new Vector3(10f, 2.4f, 0f) };
        // Apollo's sun lens: a gold disc on a tall pole that catches the sun and sends a steady shaft onto mirror 1
        // (the real sun moves about 0.2 degrees a second, which would drag a finished mirror 1 off mirror 2).
        private static readonly Vector3 LensLayout = new Vector3(-12f, 9f, 12f);
        private static readonly Vector2 ScreenFrom = new Vector2(-5f, 5f);
        private static readonly Vector2 ScreenTo = new Vector2(7f, 5f);
        private static readonly Color Bronze = new Color(0.8f, 0.6f, 0.3f);
        private static readonly Color Sunlight = new Color(1f, 0.9f, 0.45f);
        private static readonly string[] Ordinal = { "mirror 1", "mirror 2", "mirror 3" };
        private static int _solidMask;

        private readonly ChallengeProp[] _mirrors = new ChallengeProp[Mirrors];
        private readonly Transform[] _faces = new Transform[Mirrors];
        private readonly Transform[] _cranks = new Transform[Mirrors];
        private readonly Quaternion[] _crankFacing = new Quaternion[Mirrors];
        private readonly float[] _yaw = new float[Mirrors];
        private readonly float[] _pitch = new float[Mirrors];
        private readonly float[] _checkYaw = new float[Mirrors];
        private readonly float[] _checkPitch = new float[Mirrors];
        private readonly Vector3[] _points = new Vector3[8];
        private LineRenderer _beam;
        private LineRenderer _sunShaft;
        private Transform _spot;
        private Light _altarGlow;
        private Vector3 _altar;
        private Vector3 _altarTop;
        private Vector3 _lens;
        private Vector3 _columnTop;
        private float _nextCheck;

        // The holder's own computer.
        private PlayerLook _grabbedLook;
        private int _localHeld = -1;
        private float _localYaw;
        private float _localPitch;
        private float _nextSend;
        private bool _unsent;
        private string _landsOn = string.Empty;

        public override God God => God.Apollo;
        public override int Trial => 1;
        public override string Title => "The Mirrors of Phoibeion";
        public override bool AvailableNow => SkyClock.IsDay && !SkyClock.IsStorm;
        public override string WaitText => "only by day, without a storm";
        public override string Hint => "by day, grab a bronze mirror (E) and turn it with the mouse: send the sunbeam to mirror 1, 2, 3, then onto the Sun Court altar.";
        public override string SignalText => "A beam of light rises from the Sun Column of Phoibeion: someone has won Apollo's sigil";
        public override Vector3 RewardPoint => _altarTop;
        public override Vector3 DevSpot => _altar + new Vector3(3f, 0f, 8f);

        /// <summary>Where the beam currently ends, in words (for tests and the holder's banner).</summary>
        public string LandsOn => _landsOn;

        private static int SolidMask
        {
            get
            {
                if (_solidMask == 0)
                {
                    _solidMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Character", "UI", "Ignore Raycast");
                }

                return _solidMask;
            }
        }

        protected override Transform FindAnchor()
        {
            return ChallengeKit.Find("Outskirts", "Sun Court", "Court Altar");
        }

        protected override void Build(Transform holder, Transform altar)
        {
            _altar = altar.position;
            _altarTop = _altar + Vector3.up * (altar.lossyScale.y * 0.5f + 0.2f);
            Transform disc = ChallengeKit.Find("Outskirts", "Sun Column", "Sun Disc");
            _columnTop = disc != null ? disc.position : _altar + Vector3.up * 20f;

            // The tall marble screen hiding the altar from mirrors 1 and 2.
            Vector3 a = Ground(ScreenFrom);
            Vector3 b = Ground(ScreenTo);
            Vector3 middle = (a + b) * 0.5f;
            GameObject screen = ChallengeKit.Shape(holder, PrimitiveType.Cube, new Color(0.88f, 0.86f, 0.8f),
                middle + Vector3.up * (ScreenHeight * 0.5f - 0.3f), new Vector3((b - a).magnitude, ScreenHeight, 0.6f), 0f, true);
            screen.name = "Shade Screen";
            screen.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, b - a));

            for (int i = 0; i < Mirrors; i++)
            {
                BuildMirror(holder, i);
            }

            BuildLens(holder);

            _beam = Line(holder, "Sunbeam", 0.16f);
            _sunShaft = Line(holder, "Sun Shaft", 0.35f);
            GameObject spot = ChallengeKit.Shape(holder, PrimitiveType.Sphere, Sunlight, _altar, Vector3.one * 0.35f, 4f);
            spot.name = "Sun Spot";
            _spot = spot.transform;
            ChallengeKit.Glow(_spot, _spot.position, Sunlight, 4f, 2f).transform.localPosition = Vector3.zero;
            _spot.gameObject.SetActive(false);
            _altarGlow = ChallengeKit.Glow(holder, _altarTop + Vector3.up * 0.5f, Sunlight, 8f, 0f);
        }

        private void BuildMirror(Transform holder, int i)
        {
            Vector3 foot = Ground(new Vector2(Layout[i].x, Layout[i].z));
            float height = Layout[i].y;
            Vector3 face = foot + Vector3.up * height;

            // What you grab (E) is a crank on the post at hand height, so even the high mirrors are in reach; the
            // face up top turns with it. It sits on the side of the post facing the court.
            Vector3 toCourt = Flat(_altar - foot);
            Vector3 crank = foot + Vector3.up * CrankHeight + toCourt * 0.4f;
            _mirrors[i] = ChallengeKit.Prop(holder, this, i, crank, $"Mirror {i + 1}");
            Transform wheel = new GameObject("Crank").transform;
            wheel.SetParent(_mirrors[i].transform, false);
            wheel.position = crank;
            _crankFacing[i] = Quaternion.LookRotation(toCourt);
            wheel.rotation = _crankFacing[i];
            GameObject rim = ChallengeKit.Shape(wheel, PrimitiveType.Cylinder, Bronze, crank, new Vector3(0.45f, 0.03f, 0.45f), 0.4f);
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            GameObject grip = ChallengeKit.Shape(wheel, PrimitiveType.Cylinder, new Color(0.35f, 0.25f, 0.15f), crank, new Vector3(0.06f, 0.1f, 0.06f));
            grip.transform.localPosition = new Vector3(0.17f, 0f, 0.08f);
            grip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _cranks[i] = wheel;

            // A fixed stone post up to just under the face (taller posts for the higher mirrors).
            float post = height - 0.72f;
            // A box collider that matches the post: a cylinder's own capsule collider pokes up past its top, into the face.
            GameObject column = ChallengeKit.Shape(_mirrors[i].transform, PrimitiveType.Cylinder, new Color(0.62f, 0.6f, 0.56f),
                foot + Vector3.up * (post * 0.5f), new Vector3(0.55f, post * 0.5f, 0.55f));
            column.AddComponent<BoxCollider>();
            // Numbered: i+1 gold studs round the top of the post.
            for (int n = 0; n <= i; n++)
            {
                ChallengeKit.Shape(_mirrors[i].transform, PrimitiveType.Sphere, Sunlight,
                    foot + Vector3.up * (post - 0.05f) + Quaternion.Euler(0f, n * 40f, 0f) * Vector3.forward * 0.3f, Vector3.one * 0.12f, 2f);
            }

            // The turning part: the bronze disc (its front is local +z) with a knob on the front and a handle behind.
            Transform turning = new GameObject("Face").transform;
            turning.SetParent(_mirrors[i].transform, false);
            turning.position = face;
            GameObject bronze = ChallengeKit.Shape(turning, PrimitiveType.Cylinder, Bronze, face,
                new Vector3(MirrorRadius * 2f, 0.03f, MirrorRadius * 2f), 0.5f);
            bronze.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            GameObject back = ChallengeKit.Shape(turning, PrimitiveType.Cylinder, new Color(0.3f, 0.25f, 0.2f), face,
                new Vector3(MirrorRadius * 2.08f, 0.03f, MirrorRadius * 2.08f));
            back.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            back.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            GameObject knob = ChallengeKit.Shape(turning, PrimitiveType.Sphere, Sunlight, face, Vector3.one * 0.12f, 2f);
            knob.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            _faces[i] = turning;
        }

        private void BuildLens(Transform holder)
        {
            Vector3 foot = Ground(new Vector2(LensLayout.x, LensLayout.z));
            _lens = foot + Vector3.up * LensLayout.y;
            GameObject pole = ChallengeKit.Shape(holder, PrimitiveType.Cylinder, new Color(0.9f, 0.88f, 0.82f),
                foot + Vector3.up * ((LensLayout.y - 0.6f) * 0.5f), new Vector3(0.45f, (LensLayout.y - 0.6f) * 0.5f, 0.45f));
            pole.name = "Sun Lens Pole";
            pole.AddComponent<BoxCollider>();
            Transform lens = new GameObject("Sun Lens").transform;
            lens.SetParent(holder, false);
            lens.position = _lens;
            lens.rotation = Quaternion.LookRotation(_faces[0].position - _lens);
            GameObject gold = ChallengeKit.Shape(lens, PrimitiveType.Cylinder, Sunlight, _lens, new Vector3(LensRadius * 2f, 0.05f, LensRadius * 2f), 3f);
            gold.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            GameObject rim = ChallengeKit.Shape(lens, PrimitiveType.Cylinder, Bronze, _lens, new Vector3(LensRadius * 2.2f, 0.04f, LensRadius * 2.2f), 0.5f);
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rim.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            ChallengeKit.Glow(lens, _lens, Sunlight, 10f, 1.5f);
        }

        /// <summary>Which way the steady shaft from the sun lens travels into mirror 1.</summary>
        private Vector3 Incoming => (_faces[0].position - _lens).normalized;

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        private Vector3 Ground(Vector2 local)
        {
            return ChallengeKit.Ground(_altar + new Vector3(local.x, 2f, local.y), 6f);
        }

        private static LineRenderer Line(Transform holder, string name, float width)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(holder, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.material = ChallengeKit.ClearMaterial(new Color(Sunlight.r, Sunlight.g, Sunlight.b, 0.85f));
            line.widthMultiplier = width;
            line.numCapVertices = 3;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.positionCount = 0;
            return line;
        }

        // ---------- Angles ----------

        private static float YawOf(ChallengeSync s, int mirror)
        {
            return mirror == 0 ? s.A : mirror == 1 ? s.B : s.C;
        }

        private static float PitchOf(ChallengeSync s, int mirror)
        {
            return mirror == 0 ? s.D : mirror == 1 ? s.E : s.F;
        }

        private static void SetAngles(ref ChallengeSync s, int mirror, float yaw, float pitch)
        {
            yaw = Mathf.Repeat(yaw, 360f);
            pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
            if (mirror == 0)
            {
                s.A = yaw;
                s.D = pitch;
            }
            else if (mirror == 1)
            {
                s.B = yaw;
                s.E = pitch;
            }
            else
            {
                s.C = yaw;
                s.F = pitch;
            }
        }

        /// <summary>The way a mirror's face points, from its turn and tilt (tilt up is positive).</summary>
        private static Vector3 Normal(float yaw, float pitch)
        {
            return Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
        }

        private static void Angles(Vector3 normal, out float yaw, out float pitch)
        {
            yaw = Mathf.Repeat(Mathf.Atan2(normal.x, normal.z) * Mathf.Rad2Deg, 360f);
            pitch = Mathf.Asin(Mathf.Clamp(normal.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        private static bool SunUp(out Vector3 sunlight)
        {
            Light sun = RenderSettings.sun;
            sunlight = sun != null ? sun.transform.forward : Vector3.down;
            return SkyClock.IsDay && !SkyClock.IsStorm && sunlight.y < -0.05f;
        }

        // ---------- The beam ----------

        /// <summary>
        /// Follows the sunbeam from mirror 1. Fills _points (the first is mirror 1) and returns how many, whether it
        /// reached the altar the right way, and a few words on where it ends.
        /// </summary>
        private int Trace(float[] yaw, float[] pitch, out bool reached, out string landsOn)
        {
            reached = false;
            int count = 0;
            if (!SunUp(out _))
            {
                landsOn = "nothing: the sun is hidden";
                return 0;
            }

            Vector3 sunlight = Incoming;
            if (Vector3.Dot(Normal(yaw[0], pitch[0]), -sunlight) <= 0.02f)
            {
                landsOn = "nothing: mirror 1 faces away from the sun lens";
                return 0;
            }

            Vector3 p = _faces[0].position;
            Vector3 dir = Vector3.Reflect(sunlight, Normal(yaw[0], pitch[0])).normalized;
            int current = 0;
            _points[count++] = p;
            while (count < _points.Length)
            {
                float best = SegmentLength;
                int hitMirror = -1;
                bool hitBack = false;
                bool hitAltar = false;

                for (int j = 0; j < Mirrors; j++)
                {
                    if (j == current)
                    {
                        continue;
                    }

                    Vector3 n = Normal(yaw[j], pitch[j]);
                    float facing = Vector3.Dot(dir, n);
                    if (Mathf.Abs(facing) < 0.0001f)
                    {
                        continue;
                    }

                    float t = Vector3.Dot(_faces[j].position - p, n) / facing;
                    if (t > 0.05f && t < best && (p + dir * t - _faces[j].position).magnitude <= MirrorRadius)
                    {
                        best = t;
                        hitMirror = j;
                        hitBack = facing > 0f;
                    }
                }

                if (RaySphere(p, dir, _altarTop, AltarRadius, out float altarAt) && altarAt < best)
                {
                    best = altarAt;
                    hitAltar = true;
                    hitMirror = -1;
                }

                bool blocked = CastSolid(p, dir, best, out float wallAt);
                if (blocked)
                {
                    best = wallAt;
                }

                _points[count++] = p + dir * best;
                if (blocked)
                {
                    landsOn = "a wall or the ground";
                    return count;
                }

                if (hitAltar)
                {
                    reached = current == 2;
                    landsOn = reached ? "THE ALTAR" : "the altar, but it must come from mirror 3";
                    return count;
                }

                if (hitMirror < 0)
                {
                    landsOn = "the open sky";
                    return count;
                }

                if (hitBack)
                {
                    landsOn = "the back of " + Ordinal[hitMirror];
                    return count;
                }

                if (hitMirror != current + 1)
                {
                    landsOn = Ordinal[hitMirror] + ", but out of order (1, then 2, then 3)";
                    return count;
                }

                // A clean hit on the next mirror: it bounces on.
                dir = Vector3.Reflect(dir, Normal(yaw[hitMirror], pitch[hitMirror])).normalized;
                p = _faces[hitMirror].position;
                current = hitMirror;
            }

            landsOn = string.Empty;
            return count;
        }

        private static bool RaySphere(Vector3 origin, Vector3 dir, Vector3 center, float radius, out float at)
        {
            Vector3 to = center - origin;
            float along = Vector3.Dot(to, dir);
            float miss = (to - dir * along).sqrMagnitude;
            at = along - Mathf.Sqrt(Mathf.Max(0f, radius * radius - miss));
            return along > 0f && miss <= radius * radius;
        }

        // The first solid thing (walls, the ground, the screen, posts) along the beam. Characters don't stop it, and
        // the mirrors' turning parts have no colliders.
        private static bool CastSolid(Vector3 origin, Vector3 dir, float length, out float at)
        {
            const float start = 0.06f;
            if (Physics.Raycast(origin + dir * start, dir, out RaycastHit hit, Mathf.Max(0f, length - start), SolidMask,
                    QueryTriggerInteraction.Ignore))
            {
                at = hit.distance + start;
                return true;
            }

            at = length;
            return false;
        }

        // ---------- Every frame, every computer ----------

        protected override void Draw(ChallengeSync s)
        {
            bool open = s.State == ChallengeStatus.Ready || s.State == ChallengeStatus.Active;
            UpdateGrab(s, open);

            for (int i = 0; i < Mirrors; i++)
            {
                if (i == _localHeld)
                {
                    _yaw[i] = _localYaw;
                    _pitch[i] = _localPitch;
                    _faces[i].rotation = Quaternion.Euler(-_pitch[i], _yaw[i], 0f);
                    continue;
                }

                // Someone else's turning glides smoothly between the updates from the host.
                Quaternion want = Quaternion.Euler(-PitchOf(s, i), YawOf(s, i), 0f);
                _faces[i].rotation = Quaternion.RotateTowards(_faces[i].rotation, want, 400f * Time.deltaTime);
                Angles(_faces[i].forward, out _yaw[i], out _pitch[i]);
            }

            // The cranks spin as their mirrors turn, so you can see which one someone is working.
            for (int i = 0; i < Mirrors; i++)
            {
                _cranks[i].rotation = _crankFacing[i] * Quaternion.Euler(0f, 0f, _yaw[i] * 2f + _pitch[i] * 3f);
            }

            int count = open ? Trace(_yaw, _pitch, out _, out _landsOn) : 0;
            _beam.positionCount = count;
            for (int i = 0; i < count; i++)
            {
                _beam.SetPosition(i, _points[i]);
            }

            // The lens shines on mirror 1 whenever the sun is up, even before mirror 1 faces it.
            bool shining = open && SunUp(out _);
            _sunShaft.positionCount = shining ? 2 : 0;
            if (shining)
            {
                _sunShaft.SetPosition(0, _lens);
                _sunShaft.SetPosition(1, _faces[0].position);
            }

            _spot.gameObject.SetActive(count > 1);
            if (count > 1)
            {
                _spot.position = _points[count - 1];
            }

            _altarGlow.intensity = s.State == ChallengeStatus.Won ? 3f : 0f;
        }

        // The holder's computer: the mouse turns the held mirror (live), and the angles go to the host.
        private void UpdateGrab(ChallengeSync s, bool open)
        {
            PlayerIdentity local = LocalPlayer();
            int held = open && local != null && IsHolder(s, local) && s.Progress > 0 ? s.Progress - 1 : -1;
            if (held != _localHeld)
            {
                ReleaseLook();
                _localHeld = held;
                if (held >= 0)
                {
                    _grabbedLook = local.GetComponent<PlayerLook>();
                    _grabbedLook.TakeLook(this, true);
                    _localYaw = YawOf(s, held);
                    _localPitch = PitchOf(s, held);
                    _unsent = false;
                }
            }

            if (_localHeld < 0 || _grabbedLook == null)
            {
                return;
            }

            Vector2 turn = _grabbedLook.ConsumeTakenLook() * TurnPerLook;
            if (turn.sqrMagnitude > 0f)
            {
                _localYaw = Mathf.Repeat(_localYaw + turn.x, 360f);
                _localPitch = Mathf.Clamp(_localPitch + turn.y, MinPitch, MaxPitch);
                _unsent = true;
            }

            if (_unsent && Time.unscaledTime >= _nextSend)
            {
                _nextSend = Time.unscaledTime + SendEvery;
                _unsent = false;
                Manager.SendInput(Index, new Vector4(_localHeld, _localYaw, _localPitch, 0f));
            }
        }

        private void ReleaseLook()
        {
            if (_grabbedLook != null)
            {
                _grabbedLook.TakeLook(this, false);
                _grabbedLook = null;
            }
        }

        private static PlayerIdentity LocalPlayer()
        {
            NetworkManager network = NetworkManager.Singleton;
            NetworkObject mine = network != null && network.LocalClient != null ? network.LocalClient.PlayerObject : null;
            return mine != null ? mine.GetComponent<PlayerIdentity>() : null;
        }

        /// <summary>The holder's computer: turns the held mirror as if the mouse had moved (tests).</summary>
        public void DevTurnHeld(float yaw, float pitch)
        {
            if (_localHeld >= 0)
            {
                _localYaw = Mathf.Repeat(yaw, 360f);
                _localPitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
                _unsent = true;
            }
        }

        // ---------- Using (host) ----------

        public override bool IsAvailableTo(int prop, PlayerIdentity player)
        {
            ChallengeSync s = State;
            return s.Holder == 0 || (IsHolder(s, player) && s.Progress == prop + 1);
        }

        public override string Prompt(int prop, PlayerIdentity player)
        {
            ChallengeSync s = State;
            if (IsHolder(s, player) && s.Progress == prop + 1)
            {
                return $"Let go of mirror {prop + 1} (the mouse turns and tilts it)";
            }

            if (s.Holder != 0)
            {
                return "Someone is turning a mirror";
            }

            return SunUp(out _) ? $"Grab mirror {prop + 1} (the mouse turns it)" : $"Grab mirror {prop + 1} (no sun now: it only works by day)";
        }

        protected override bool OnUse(int prop, PlayerIdentity player, ref ChallengeSync s)
        {
            if (IsHolder(s, player))
            {
                OnHolderLost(ref s);
                return true;
            }

            if (s.Holder != 0)
            {
                return false;
            }

            s.Holder = player.NetworkObjectId;
            s.Progress = (byte)(prop + 1);
            s.State = ChallengeStatus.Active;
            return true;
        }

        public override bool ServerInput(PlayerIdentity player, Vector4 value, ref ChallengeSync s)
        {
            int mirror = Mathf.RoundToInt(value.x);
            if (mirror < 0 || mirror >= Mirrors || s.Progress != mirror + 1)
            {
                return false;
            }

            SetAngles(ref s, mirror, value.y, value.z);
            return true;
        }

        public override bool LocksHands(ChallengeSync s)
        {
            return s.Holder != 0 && s.Progress > 0;
        }

        public override void OnHolderLost(ref ChallengeSync s)
        {
            s.Progress = 0;
            base.OnHolderLost(ref s);
        }

        public override void OnOpen(ref ChallengeSync s)
        {
            // Each mirror starts pointing somewhere random.
            System.Random random = new System.Random(s.Seed);
            for (int i = 0; i < Mirrors; i++)
            {
                SetAngles(ref s, i, (float)random.NextDouble() * 360f, -10f + (float)random.NextDouble() * 40f);
            }
        }

        public override bool ServerTick(ref ChallengeSync s)
        {
            if (!IsBuilt)
            {
                return false;
            }

            // Walking off (or being knocked away) lets go.
            if (s.Holder != 0 && s.Progress > 0 && !Near(Find(s.Holder), _mirrors[s.Progress - 1].transform.position, HoldReach))
            {
                OnHolderLost(ref s);
                return true;
            }

            if (Time.time < _nextCheck)
            {
                return false;
            }

            // The win is judged from the shared angles, the same ones everyone sees.
            _nextCheck = Time.time + 0.2f;
            for (int i = 0; i < Mirrors; i++)
            {
                _checkYaw[i] = YawOf(s, i);
                _checkPitch[i] = PitchOf(s, i);
            }

            Trace(_checkYaw, _checkPitch, out bool reached, out _);
            if (reached)
            {
                Manager.ServerWin(Index);
            }

            return false;
        }

        // While you hold a mirror, the small E prompt box says where the beam lands right now (it refreshes every
        // frame), instead of a banner that would cover the view you are aiming at.
        public override string Details(int prop, PlayerIdentity player)
        {
            if (_localHeld == prop && IsHolder(State, player))
            {
                return string.IsNullOrEmpty(_landsOn) ? "Move the mouse to turn and tilt it." : $"The beam reaches: {_landsOn}";
            }

            return Title;
        }

        /// <summary>The exact angles that solve it with the sun where it is now (dev panel and tests).</summary>
        public bool TrySolve(float[] yaw, float[] pitch)
        {
            if (!IsBuilt || !SunUp(out _))
            {
                return false;
            }

            Vector3[] incoming = { Incoming, (_faces[1].position - _faces[0].position).normalized, (_faces[2].position - _faces[1].position).normalized };
            Vector3[] outgoing = { incoming[1], incoming[2], (_altarTop - _faces[2].position).normalized };
            for (int i = 0; i < Mirrors; i++)
            {
                Angles((outgoing[i] - incoming[i]).normalized, out yaw[i], out pitch[i]);
            }

            return true;
        }

        public override void DevComplete()
        {
            ChallengeSync s = State;
            float[] yaw = new float[Mirrors];
            float[] pitch = new float[Mirrors];
            if (TrySolve(yaw, pitch))
            {
                for (int i = 0; i < Mirrors; i++)
                {
                    SetAngles(ref s, i, yaw[i], pitch[i]);
                }
            }

            OnHolderLost(ref s);
            Manager.ServerWrite(Index, s);
            Manager.ServerWin(Index);
        }

        public override void PlaySignal(Vector3 reward)
        {
            MagicVisuals.Pillar(_columnTop, Sunlight, 140f, 3f, 90f);
            MagicVisuals.Burst(_altarTop, Sunlight, 3f);
            SynthSounds.PlayAt(SynthSounds.Chime, _columnTop, 1f, true);
        }
    }
}
