using System.Collections.Generic;
using SurvivalGame.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalGame.Characters
{
    /// <summary>
    /// The bean's parts and how they hang together. One tree, built once, under the character's "Model":
    /// <code>
    /// Model
    ///  └ Bean               (follows crouch height only)
    ///     └ Hips            (the one joint the whole body hangs from: bounce, lean, turn; never scaled)
    ///        ├ Body         (the bean itself, squashed and stretched; face, clothes, armor and cape are its children)
    ///        ├ Leg L / R    (hip joints; the foot hangs from the ankle)
    ///        └ Arm L / R    (shoulder joints; the arm stretches from the shoulder to wherever the hand is)
    /// </code>
    /// Legs and arms hang from Hips, not from Body, so squashing the body never shears them, and every part is a child of
    /// Hips so they can never drift apart. Nothing else in the project moves these transforms: <see cref="BeanAnimator"/>
    /// is the only writer.
    /// </summary>
    public sealed class BeanRig
    {
        public const int Left = 0;
        public const int Right = 1;

        private static Material _eye;
        private static Material _pupil;
        private static Material _mouth;

        public Transform Bean { get; private set; }
        public Transform Hips { get; private set; }
        public Transform Body { get; private set; }
        public Transform HeadTop { get; private set; }
        public Transform Face { get; private set; }

        public readonly Transform[] Legs = new Transform[2];
        public readonly Transform[] Ankles = new Transform[2];
        public readonly Transform[] Arms = new Transform[2];
        public readonly Transform[] ArmMeshes = new Transform[2];
        public readonly Transform[] ShoulderBlobs = new Transform[2];
        public readonly Transform[] Hands = new Transform[2];
        public readonly Transform[] Eyes = new Transform[2];
        public readonly Transform[] Pupils = new Transform[2];
        public Transform Mouth { get; private set; }
        public Transform Tuft { get; private set; }

        /// <summary>Everything in the player's colour or skin that flashes when the character is hit.</summary>
        public readonly List<Renderer> SkinRenderers = new List<Renderer>();

        public Material Skin { get; private set; }
        public Material Limb { get; private set; }
        public Material Hand { get; private set; }

        public const float ArmThickness = 0.13f;
        public const float LegRadius = 0.082f;
        public const float HipSpread = 0.105f;
        public const float AnkleDepth = 0.25f;
        public const float FootLength = 0.15f;

        /// <summary>Shoulder height on the body (body space) and how far out from the middle (a share of the width there).</summary>
        public const float ShoulderHeight = 0.86f;

        public static Vector3 ShoulderOffset(int side)
        {
            Vector2 r = BeanShape.Radii(ShoulderHeight);
            return new Vector3((side == Right ? 1f : -1f) * r.x * 0.93f, ShoulderHeight, 0f);
        }

        public static BeanRig Build(Transform model, Color color)
        {
            BeanRig rig = new BeanRig();
            rig.BuildAll(model, color);
            return rig;
        }

        private void BuildAll(Transform model, Color color)
        {
            Skin = StylizedShader.Make(color, "Bean Skin (runtime)");
            Limb = StylizedShader.Make(color * 0.86f, "Bean Limb (runtime)");
            Hand = StylizedShader.Make(Color.Lerp(color, Color.white, 0.4f), "Bean Hand (runtime)");
            foreach (Material material in new[] { Skin, Limb, Hand })
            {
                StylizedShader.Tune(material, 0.35f, 0.25f);
            }

            if (_eye == null)
            {
                _eye = StylizedShader.Make(new Color(0.98f, 0.98f, 0.96f), "Bean Eye");
                _pupil = StylizedShader.Make(new Color(0.07f, 0.06f, 0.08f), "Bean Pupil");
                _mouth = StylizedShader.Make(new Color(0.22f, 0.07f, 0.09f), "Bean Mouth");
                StylizedShader.Tune(_eye, 0.7f, 0f);
                StylizedShader.Tune(_pupil, 0.8f, 0f);
                StylizedShader.Tune(_mouth, 0.2f, 0f);
            }

            Bean = new GameObject("Bean").transform;
            Bean.SetParent(model, false);
            Hips = new GameObject("Hips").transform;
            Hips.SetParent(Bean, false);
            Hips.localPosition = Vector3.up * BeanShape.LegLength;

            // The body: one smooth mesh from the hips to the top of the head.
            GameObject body = new GameObject("Body");
            Body = body.transform;
            Body.SetParent(Hips, false);
            body.AddComponent<MeshFilter>().sharedMesh = BeanShape.BuildBody();
            MeshRenderer bodyRenderer = body.AddComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = Skin;
            SkinRenderers.Add(bodyRenderer);

            HeadTop = new GameObject("Head Top").transform;
            HeadTop.SetParent(Body, false);
            HeadTop.localPosition = Vector3.up * BeanShape.Height;

            BuildFace();
            for (int side = 0; side < 2; side++)
            {
                BuildLeg(side);
                BuildArm(side);
            }
        }

        // Two big eyes and a small mouth on the front, a tuft of hair on top (so front and back read from afar).
        private void BuildFace()
        {
            Face = new GameObject("Face").transform;
            Face.SetParent(Body, false);

            float eyeY = BeanShape.Height * 0.745f;
            for (int side = 0; side < 2; side++)
            {
                float sign = side == Right ? 1f : -1f;
                float angle = sign * 21f;
                Vector3 point = BeanShape.SurfacePoint(angle, eyeY, -0.008f);
                Vector3 normal = BeanShape.SurfaceNormal(angle, eyeY);
                Quaternion facing = Quaternion.LookRotation(normal, Vector3.up);

                Transform eye = Part(PrimitiveType.Sphere, Face, point, facing, new Vector3(0.115f, 0.15f, 0.05f), _eye, false);
                Eyes[side] = eye;
                Pupils[side] = Part(PrimitiveType.Sphere, eye, new Vector3(0f, 0f, 0.38f), Quaternion.identity,
                    new Vector3(0.55f, 0.52f, 0.5f), _pupil, false);
            }

            Vector3 mouth = BeanShape.SurfacePoint(0f, BeanShape.Height * 0.655f, -0.006f);
            Mouth = Part(PrimitiveType.Sphere, Face, mouth, Quaternion.identity, new Vector3(0.085f, 0.026f, 0.03f), _mouth, false);

            Tuft = new GameObject("Hair Tuft").transform;
            Tuft.SetParent(Body, false);
            Tuft.localPosition = new Vector3(0f, BeanShape.Height - 0.015f, -0.02f);
            Tuft.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            Material hair = Limb;
            Part(PrimitiveType.Capsule, Tuft, new Vector3(0f, 0.045f, 0f), Quaternion.Euler(0f, 0f, 14f), new Vector3(0.05f, 0.06f, 0.05f), hair, true);
            Part(PrimitiveType.Capsule, Tuft, new Vector3(-0.035f, 0.03f, 0.01f), Quaternion.Euler(0f, 0f, 48f), new Vector3(0.04f, 0.045f, 0.04f), hair, true);
        }

        // A stubby leg: one rounded piece from the hip to the ankle, then a rounded foot that points forward.
        private void BuildLeg(int side)
        {
            float sign = side == Right ? 1f : -1f;
            Transform leg = new GameObject(side == Right ? "Leg R" : "Leg L").transform;
            leg.SetParent(Hips, false);
            leg.localPosition = new Vector3(sign * HipSpread, 0f, 0f);
            Legs[side] = leg;

            // From a little above the hip (inside the body) down to the ankle.
            float top = 0.07f;
            float length = top + AnkleDepth;
            SkinRenderers.Add(Part(PrimitiveType.Capsule, leg, new Vector3(0f, (top - AnkleDepth) * 0.5f, 0f), Quaternion.identity,
                new Vector3(LegRadius * 2f, length * 0.5f, LegRadius * 2f), Limb, true).GetComponent<Renderer>());

            Transform ankle = new GameObject("Ankle").transform;
            ankle.SetParent(leg, false);
            ankle.localPosition = new Vector3(0f, -AnkleDepth, 0f);
            Ankles[side] = ankle;
            SkinRenderers.Add(Part(PrimitiveType.Sphere, ankle, new Vector3(0f, -0.04f, 0.045f), Quaternion.identity,
                new Vector3(0.175f, 0.1f, 0.27f), Hand, true).GetComponent<Renderer>());
        }

        // An arm is a rubber capsule from the shoulder to the hand; it stretches (and thins) to reach.
        private void BuildArm(int side)
        {
            Transform arm = new GameObject(side == Right ? "Arm R" : "Arm L").transform;
            arm.SetParent(Hips, false);
            Arms[side] = arm;
            Transform mesh = Part(PrimitiveType.Capsule, arm, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), Vector3.one, Limb, true);
            // A rounded shoulder blob makes the arm wider where it joins the body.
            ShoulderBlobs[side] = Part(PrimitiveType.Sphere, arm, Vector3.zero, Quaternion.identity, Vector3.one * (ArmThickness * 1.75f), Limb, true);
            ArmMeshes[side] = mesh;
            SkinRenderers.Add(mesh.GetComponent<Renderer>());
            Transform hand = Part(PrimitiveType.Sphere, arm, Vector3.zero, Quaternion.identity, Vector3.one * (ArmThickness * 1.45f), Hand, true);
            Hands[side] = hand;
            SkinRenderers.Add(hand.GetComponent<Renderer>());
        }

        /// <summary>Lays an arm from its shoulder to a hand position (both in world space).</summary>
        public void ReachArm(int side, Vector3 shoulder, Vector3 hand, Vector3 up)
        {
            Vector3 offset = hand - shoulder;
            float length = Mathf.Clamp(offset.magnitude, 0.16f, 1.6f);
            Transform arm = Arms[side];
            arm.position = shoulder;
            if (offset.sqrMagnitude > 1e-6f)
            {
                arm.rotation = Quaternion.LookRotation(offset, up);
            }

            // Rubber: a longer arm is thinner, a shorter one fatter, so the volume stays about the same.
            float thick = ArmThickness * Mathf.Clamp(Mathf.Sqrt(0.34f / length), 0.72f, 1.18f);
            ArmMeshes[side].localPosition = new Vector3(0f, 0f, length * 0.5f);
            ArmMeshes[side].localScale = new Vector3(thick, length * 0.5f, thick);
            ShoulderBlobs[side].localScale = Vector3.one * (ArmThickness * 1.75f * Mathf.Clamp(thick / ArmThickness, 0.85f, 1.05f));
            Hands[side].localPosition = new Vector3(0f, 0f, length);
            Hands[side].localScale = Vector3.one * (ArmThickness * 1.45f * Mathf.Clamp(thick / ArmThickness, 0.9f, 1.1f));
        }

        public void SetColor(Color color)
        {
            Skin.color = color;
            Limb.color = color * 0.86f;
            Hand.color = Color.Lerp(color, Color.white, 0.4f);
        }

        /// <summary>One collider-free, tinted primitive; casts shadows when asked.</summary>
        public static Transform Part(PrimitiveType shape, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale,
            Material material, bool castShadows)
        {
            GameObject piece = Primitives.Create(shape);
            Collider collider = piece.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            piece.name = shape.ToString();
            piece.transform.SetParent(parent, false);
            piece.transform.SetLocalPositionAndRotation(position, rotation);
            piece.transform.localScale = scale;
            Renderer renderer = piece.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return piece.transform;
        }
    }
}
