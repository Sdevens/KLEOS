using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// What every character wears: a weapon belt with a pouch, a Greek-style tunic and a cloak that
    /// streams out behind when running, plus any armor put on from the inventory (helmet, chest
    /// piece, leg armor and boots). Putting a piece on plays a quick fitting animation. Everything is
    /// gray-box shapes. Looks only, and works for other players too.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(WeaponMotion))]
    [RequireComponent(typeof(FightStance))]
    public class PlayerAttire : MonoBehaviour
    {
        private static readonly Color Cream = new Color(0.92f, 0.87f, 0.72f);
        private static readonly Color Trim = new Color(0.15f, 0.32f, 0.58f);
        private static readonly Color Leather = new Color(0.27f, 0.17f, 0.1f);
        private static readonly Color Gold = new Color(0.85f, 0.68f, 0.2f);
        private static readonly Color Crimson = new Color(0.55f, 0.1f, 0.14f);

        private static readonly ArmorSlot[] Slots = { ArmorSlot.Helmet, ArmorSlot.Chest, ArmorSlot.Legs, ArmorSlot.Boots };

        // One piece of armor on the body: what is shown, its model(s), and its fitting animation.
        private class Worn
        {
            public ItemDefinition Item;
            public readonly List<Transform> Models = new List<Transform>();
            public float FitStart = float.NegativeInfinity;
            public Vector3 From;

            // Armor is drawn for a taller, slimmer body; this squeezes each piece onto the chunky one.
            public Vector3 BasePosition;
            public Vector3 BaseScale = Vector3.one;
        }

        [Header("Cloak")]
        [Tooltip("How far the cloak streams back at a full run, in degrees.")]
        [SerializeField, Range(0f, 80f)] private float _cloakRunAngle = 35f;
        [SerializeField, Min(0.01f)] private float _cloakSmoothTime = 0.15f;

        [Header("Fit")]
        [Tooltip("How wide leg armor and boots are drawn compared with how the pieces were authored, to fit the skinned legs.")]
        [SerializeField, Range(0.3f, 1f)] private float _legArmorFit = 0.62f;

        [Header("Putting armor on")]
        [Tooltip("How long the fitting animation takes, in seconds.")]
        [SerializeField, Min(0.1f)] private float _fitTime = 0.5f;
        [Tooltip("How far a piece starts away from its place, in meters.")]
        [SerializeField, Min(0f)] private float _fitDistance = 0.7f;
        [Tooltip("How much bigger it starts, so it seems to snap on.")]
        [SerializeField, Min(0f)] private float _fitPop = 0.25f;

        private readonly Worn[] _worn = new Worn[Slots.Length];

        private PlayerInventory _inventory;
        private PlayerController _controller;
        private WeaponMotion _motion;
        private FightStance _stance;
        private Transform _model;
        private Transform _staticRoot;
        private Transform _armorRoot;
        private Transform _cloak;
        private Material _cloakMaterial;
        private Material _hemMaterial;
        private Renderer _seatRenderer;
        private float _cloakAngle;
        private float _cloakVelocity;
        private bool _hasSeenArmor;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _controller = GetComponent<PlayerController>();
            _motion = GetComponent<WeaponMotion>();
            _stance = GetComponent<FightStance>();
            _model = transform.Find("Model");
            if (_model == null)
            {
                enabled = false;
                return;
            }

            for (int i = 0; i < _worn.Length; i++)
            {
                _worn[i] = new Worn();
            }

            // Everything below sits on the torso, so it turns with the stance and squashes when crouching.
            Transform pivot = _stance.Pivot;
            _staticRoot = new GameObject("Attire").transform;
            _staticRoot.SetParent(pivot, false);
            _armorRoot = new GameObject("Armor").transform;
            _armorRoot.SetParent(pivot, false);

            BuildTunic();
            BuildBelt();
            BuildCloak();
        }

        // Everything below is drawn for the human body: legs 0 to 0.82 m, a torso from 0.82 to 1.4 m (0.46 m wide
        // and about 0.29 m deep at the chest, 0.29 m wide at the waist, about 1.07 m up) and the head above it.
        // The player's color is the torso.
        private void BuildTunic()
        {
            // A short flared skirt (the chiton's hem) from the waist down to mid-thigh, with a border in the player's
            // colour; the legs show below it. Built as a ring so it hangs like cloth, not like a bucket.
            Mesh skirt = RingMesh(0.185f, 0.15f, 0.27f, 0.215f, 0.9f, 0.6f, 28, 0f);
            MeshPart("Skirt", skirt, new Vector3(0f, 0f, 0f), Cream, false);
            Mesh hem = RingMesh(0.2596f, 0.2071f, 0.2727f, 0.2172f, 0.645f, 0.6f, 28, 0f);
            MeshPart("Hem", hem, new Vector3(0f, 0f, 0.002f), Trim, true);

            // A sash across the chest, like a draped chiton.
            Part(PrimitiveType.Cube, new Vector3(0f, 1.2f, 0.15f), new Vector3(0.07f, 0.4f, 0.035f), Cream,
                Quaternion.Euler(-10f, 0f, 38f));
        }

        private void BuildBelt()
        {
            Part(PrimitiveType.Cylinder, new Vector3(0f, 1.04f, 0f), new Vector3(0.31f, 0.025f, 0.23f), Leather);
            Part(PrimitiveType.Cube, new Vector3(0f, 1.04f, 0.115f), new Vector3(0.07f, 0.06f, 0.025f), Gold);

            // The pouch hangs on the back left of the belt, facing outward.
            Vector3 position = new Vector3(-0.16f, 0.98f, -0.1f);
            Quaternion facing = Quaternion.LookRotation(new Vector3(position.x, 0f, position.z));
            Part(PrimitiveType.Cube, position, new Vector3(0.11f, 0.12f, 0.07f), Leather, facing);
            Part(PrimitiveType.Cube, position + new Vector3(0f, 0.05f, 0f) + facing * Vector3.forward * 0.01f,
                new Vector3(0.12f, 0.035f, 0.08f), Gold, facing);
        }

        private void BuildCloak()
        {
            // The cloak hangs from the shoulders and swings about its top edge: a curved, tapering sheet that wraps a
            // little round the back instead of a flat slab.
            _cloak = new GameObject("Cloak").transform;
            _cloak.SetParent(_staticRoot, false);
            _cloak.localPosition = new Vector3(0f, 1.36f, -0.1f);
            GameObject sheet = new GameObject("Cloak Sheet");
            sheet.transform.SetParent(_cloak, false);
            sheet.AddComponent<MeshFilter>().sharedMesh = CloakMesh(0.2f, 0.42f, 0.8f);
            MeshRenderer sheetRenderer = sheet.AddComponent<MeshRenderer>();
            Material cloakMaterial = SurvivalGame.World.StylizedShader.Make(Crimson, "Cloak (runtime)");
            cloakMaterial.SetFloat("_Cull", 0f);
            sheetRenderer.sharedMaterial = cloakMaterial;
            _cloakMaterial = cloakMaterial;
            sheetRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // A gold clasp at the shoulder.
            Part(PrimitiveType.Sphere, new Vector3(0.17f, 1.3f, 0.1f), Vector3.one * 0.065f, Gold);
        }

        // A ring of cloth between two heights: elliptical radii at the top and at the bottom, open at both ends.
        private static Mesh RingMesh(float topX, float topZ, float bottomX, float bottomZ, float topY, float bottomY,
            int segments, float wave)
        {
            Vector3[] vertices = new Vector3[(segments + 1) * 2];
            int[] triangles = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                float sin = Mathf.Sin(a);
                float cos = Mathf.Cos(a);
                float ripple = Mathf.Sin(a * 7f) * wave;
                vertices[i * 2] = new Vector3(sin * topX, topY, cos * topZ);
                vertices[i * 2 + 1] = new Vector3(sin * (bottomX + ripple), bottomY, cos * (bottomZ + ripple));
            }

            for (int i = 0; i < segments; i++)
            {
                int b = i * 2;
                int k = i * 6;
                triangles[k] = b;
                triangles[k + 1] = b + 2;
                triangles[k + 2] = b + 1;
                triangles[k + 3] = b + 1;
                triangles[k + 4] = b + 2;
                triangles[k + 5] = b + 3;
            }

            Mesh mesh = new Mesh { name = "Ring" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // The cloak: narrow at the neck, wide at the hem, bowed outward at the middle and wrapping forward at the edges.
        private static Mesh CloakMesh(float topWidth, float bottomWidth, float length)
        {
            const int rows = 6;
            const int columns = 5;
            Vector3[] vertices = new Vector3[(rows + 1) * (columns + 1)];
            int[] triangles = new int[rows * columns * 6];
            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows;
                float half = Mathf.Lerp(topWidth, bottomWidth, v) * 0.5f;
                for (int c = 0; c <= columns; c++)
                {
                    float u = c / (float)columns * 2f - 1f;
                    float z = -(0.04f + 0.2f * v) + 0.1f * u * u * (0.4f + v);
                    vertices[r * (columns + 1) + c] = new Vector3(u * half, -length * v, z);
                }
            }

            int k = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int a = r * (columns + 1) + c;
                    int b = a + 1;
                    int d = a + columns + 1;
                    int e = d + 1;
                    triangles[k++] = a;
                    triangles[k++] = b;
                    triangles[k++] = d;
                    triangles[k++] = b;
                    triangles[k++] = e;
                    triangles[k++] = d;
                }
            }

            Mesh mesh = new Mesh { name = "Cloak" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void MeshPart(string name, Mesh mesh, Vector3 position, Color color, bool isHem)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_staticRoot, false);
            go.transform.localPosition = position;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            Material material = SurvivalGame.World.StylizedShader.Make(color, name + " (runtime)");
            material.SetFloat("_Cull", 0f);
            renderer.sharedMaterial = material;
            if (isHem)
            {
                _hemMaterial = material;
            }
        }

        private void Part(PrimitiveType shape, Vector3 position, Vector3 scale, Color color)
        {
            Part(shape, position, scale, color, Quaternion.identity);
        }

        private void Part(PrimitiveType shape, Vector3 position, Vector3 scale, Color color, Quaternion rotation)
        {
            WeaponModelBuilder.CreatePart(shape, _staticRoot, position, rotation, scale, color);
        }

        private void LateUpdate()
        {
            if (_model == null || !_inventory.IsSpawned)
            {
                return;
            }

            // Everything sits on the body, so crouching squashes it the same way.
            Vector3 squash = new Vector3(1f, _controller.StandingFraction, 1f);
            _staticRoot.localScale = squash;
            _armorRoot.localScale = squash;

            // The hem and cloak wear the player's colour (it used to be the torso's).
            if (_seatRenderer == null && _stance.Pivot != null)
            {
                Transform body = _stance.Pivot.Find("Body");
                _seatRenderer = body != null ? body.GetComponent<Renderer>() : null;
            }

            if (_seatRenderer != null && _seatRenderer.sharedMaterial != null)
            {
                Color seat = _seatRenderer.sharedMaterial.color;
                if (_hemMaterial != null && _hemMaterial.color != seat)
                {
                    _hemMaterial.color = seat;
                }

                Color cloak = Color.Lerp(seat, Color.black, 0.3f);
                if (_cloakMaterial != null && _cloakMaterial.color != cloak)
                {
                    _cloakMaterial.color = cloak;
                }
            }

            float target = _cloakRunAngle * _motion.Run;
            _cloakAngle = Mathf.SmoothDamp(_cloakAngle, target, ref _cloakVelocity, _cloakSmoothTime);
            _cloak.localRotation = Quaternion.Euler(_cloakAngle, 0f, 0f);

            bool dressed = false;
            for (int i = 0; i < Slots.Length; i++)
            {
                dressed |= UpdateSlot(Slots[i], _worn[i]);
            }

            // Whatever was already worn when this character appeared just shows; only new pieces animate.
            _hasSeenArmor = true;
            if (dressed)
            {
                _stance.PlayDress(_fitTime);
            }
        }

        // Shows or removes a piece of armor when what is worn changes, and slides a new one into place.
        // Returns true when a piece was just put on.
        private bool UpdateSlot(ArmorSlot slot, Worn worn)
        {
            ItemDefinition item = _inventory.GetWorn(slot);
            bool justPutOn = false;
            if (item != worn.Item)
            {
                worn.Item = item;
                foreach (Transform model in worn.Models)
                {
                    Destroy(model.gameObject);
                }

                worn.Models.Clear();
                if (item != null)
                {
                    BuildArmor(slot, item, worn);
                    if (_hasSeenArmor)
                    {
                        worn.FitStart = Time.time;
                        worn.From = GetFitDirection(slot) * _fitDistance;
                        justPutOn = true;
                    }
                    else
                    {
                        worn.FitStart = float.NegativeInfinity;
                    }
                }
            }

            if (worn.Models.Count > 0)
            {
                ApplyFit(worn);
            }

            // The tuft of hair gives way to a helmet (both are brown and would fight for the same space).
            if (slot == ArmorSlot.Helmet && _stance.Rig != null && _stance.Rig.Head != null)
            {
                Transform hair = _stance.Rig.Head.Find("Hair");
                if (hair != null && hair.gameObject.activeSelf == (item != null))
                {
                    hair.gameObject.SetActive(item == null);
                }
            }

            return justPutOn;
        }

        // Armor pieces are authored for the old tall body. Each kind is resized and moved onto the human one:
        // helmets onto the head, chest pieces onto the chest, legs and boots onto the legs.
        private void BuildArmor(ArmorSlot slot, ItemDefinition item, Worn worn)
        {
            worn.BasePosition = Vector3.zero;
            worn.BaseScale = Vector3.one;

            if (slot == ArmorSlot.Legs || slot == ArmorSlot.Boots)
            {
                // One copy on each leg, so the armor swings and steps with it. Pieces are drawn for the right leg; parts
                // below the knee go on the shin, so they bend with it.
                // The skinned legs are slimmer than the old gray-box ones (0.2 m), so the pieces are squeezed to fit them.
                worn.BaseScale = new Vector3(_legArmorFit, 1.12f, _legArmorFit);
                float knee = -_stance.KneeDepth / worn.BaseScale.y;
                for (int leg = 0; leg < 2; leg++)
                {
                    bool right = leg == 0;
                    float side = right ? 1f : -1f;
                    worn.Models.Add(BuildOnLeg(item, _stance.GetLeg(right), side, knee, true));
                    worn.Models.Add(BuildOnLeg(item, _stance.GetShinArmorAnchor(right), side, knee, false));
                }
            }
            else if (slot == ArmorSlot.Helmet)
            {
                // The cap was drawn around y = 1.85 for a head about 0.55 m wide; the new head is 0.42 m wide.
                Transform head = _stance.Rig.Head;
                worn.Models.Add(WeaponModelBuilder.BuildItem(item, head != null ? head : _armorRoot));
                // The skinned body has its own head size; the round gray-box head is only used without it.
                HumanoidBody body = GetComponent<HumanoidBody>();
                float width = body != null && body.Root != null ? body.HeadWidth : _controller.HeadSize;
                float scale = width / 0.97f;
                // Flatter and raised so it sits on top of the skull and clears the eyes.
                worn.BaseScale = new Vector3(scale, scale * 0.85f, scale);
                worn.BasePosition = new Vector3(0f, 0.14f * width / _controller.HeadSize - 1.85f * scale * 0.85f, 0f);
            }
            else
            {
                worn.Models.Add(WeaponModelBuilder.BuildItem(item, _armorRoot));
                // The chest piece was drawn around y 1.3 (1.07 m wide); the real chest is about 1.2 m up and 0.46 m wide.
                worn.BaseScale = new Vector3(0.49f, 0.6f, 0.31f);
                worn.BasePosition = new Vector3(0f, 0.42f, 0f);
            }

            foreach (Transform model in worn.Models)
            {
                model.localPosition = worn.BasePosition;
                model.localScale = worn.BaseScale;
            }
        }

        // The parts of one leg's copy above the knee (on the thigh) or below it (on the shin).
        private static Transform BuildOnLeg(ItemDefinition item, Transform leg, float side, float kneeY, bool aboveKnee)
        {
            Transform root = new GameObject(item.DisplayName + (aboveKnee ? " Model" : " Model (shin)")).transform;
            root.SetParent(leg, false);
            foreach (WeaponShapePart part in item.WornShape)
            {
                if (part.Position.y < kneeY == aboveKnee)
                {
                    continue;
                }

                Vector3 position = part.Position;
                position.x *= side;
                Vector3 euler = part.Euler;
                euler.y *= side;
                euler.z *= side;
                WeaponModelBuilder.CreatePart(part.Shape, root, position, Quaternion.Euler(euler),
                    part.Scale == Vector3.zero ? Vector3.one * 0.1f : part.Scale, part.Color);
            }

            return root;
        }

        // Helmets come down from above, chest pieces in from the front, leg pieces and boots up from below.
        private static Vector3 GetFitDirection(ArmorSlot slot)
        {
            switch (slot)
            {
                case ArmorSlot.Helmet:
                    return Vector3.up;
                case ArmorSlot.Chest:
                    return new Vector3(0f, 0.3f, 1f).normalized;
                default:
                    return Vector3.down;
            }
        }

        private void ApplyFit(Worn worn)
        {
            float t = Mathf.Clamp01((Time.time - worn.FitStart) / _fitTime);
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            Vector3 offset = worn.From * (1f - eased);
            float scale = 1f + _fitPop * (1f - eased);
            foreach (Transform model in worn.Models)
            {
                model.localPosition = worn.BasePosition + offset;
                model.localScale = worn.BaseScale * scale;
            }
        }
    }
}
