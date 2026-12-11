using SurvivalGame.Combat;
using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Characters
{
    /// <summary>
    /// What the bean wears, in clean layers cut from the body's own profile (see <see cref="BeanShape"/>):
    /// <list type="bullet">
    /// <item>clothing, 1 to 2 cm off the body: a cream tunic that flares at the hem (trim in the player's colour), a belt
    /// with a gold buckle and a pouch; and a short cape 5 cm off the back that swings;</item>
    /// <item>armor, 3 cm off the body, each piece in its own height band (helmet above the eyes, chestplate from just above
    /// the belt to the shoulders, leggings on the legs, boots on the feet), so a piece never overlaps the clothes below it.</item>
    /// </list>
    /// Putting a piece on (or taking it off) replaces the slot at once, with no animation. Every piece is a child of the
    /// body or the leg it dresses, so it squashes, leans and swings with it and can never come loose.
    /// </summary>
    public sealed class BeanOutfit
    {
        private static readonly Color Cream = new Color(0.93f, 0.88f, 0.74f);
        private static readonly Color Leather = new Color(0.30f, 0.19f, 0.11f);
        private static readonly Color Gold = new Color(0.88f, 0.70f, 0.22f);
        private static readonly Color Crimson = new Color(0.62f, 0.12f, 0.16f);
        private static readonly Color ArmorLeather = new Color(0.46f, 0.30f, 0.17f);

        private readonly BeanRig _rig;
        private readonly Transform _clothes;
        private readonly System.Collections.Generic.List<GameObject>[] _armor = new System.Collections.Generic.List<GameObject>[4];
        private readonly ItemDefinition[] _shown = new ItemDefinition[4];
        private readonly Material _creamMaterial;
        private readonly Material _trimMaterial;
        private readonly Material _leatherMaterial;
        private readonly Material _goldMaterial;
        private readonly Material _capeMaterial;
        private Transform _cape;

        public BeanOutfit(BeanRig rig, Color seat)
        {
            _rig = rig;
            _clothes = new GameObject("Clothes").transform;
            _clothes.SetParent(rig.Body, false);

            _creamMaterial = Make(Cream, "Tunic", true);
            _trimMaterial = Make(seat, "Tunic Trim", true);
            _leatherMaterial = Make(Leather, "Belt", false);
            _goldMaterial = Make(Gold, "Gold", false);
            StylizedShader.Tune(_goldMaterial, 0.6f, 0.1f);
            _capeMaterial = Make(CapeColor(seat), "Cape", true);

            BuildTunic();
            BuildBelt();
            BuildCape();
        }

        /// <summary>The cape swings about its top edge: 0 hangs straight down, positive streams it backward (degrees).</summary>
        public void SetCape(float angle, float sway)
        {
            _cape.localRotation = Quaternion.Euler(angle, 0f, sway);
        }

        /// <summary>The trim and the cape wear the player's colour.</summary>
        public void SetSeatColor(Color seat)
        {
            _trimMaterial.color = seat;
            _capeMaterial.color = CapeColor(seat);
        }

        /// <summary>Shows what is worn in one slot (null for nothing). Replaces the slot at once.</summary>
        public void Show(ArmorSlot slot, ItemDefinition item)
        {
            int index = (int)slot - 1;
            if (index < 0 || index >= _armor.Length || _shown[index] == item)
            {
                return;
            }

            _shown[index] = item;
            if (_armor[index] != null)
            {
                foreach (GameObject piece in _armor[index])
                {
                    if (piece != null)
                    {
                        Object.Destroy(piece);
                    }
                }

                _armor[index] = null;
            }

            if (slot == ArmorSlot.Helmet)
            {
                // The hair tuft makes way for a helmet.
                _rig.Tuft.gameObject.SetActive(item == null);
            }

            if (item == null)
            {
                return;
            }

            Color color = ArmorColor(item);
            List<GameObject> pieces = new List<GameObject>();
            _armor[index] = pieces;
            switch (slot)
            {
                case ArmorSlot.Helmet:
                    BuildHelmet(Group(slot, pieces), color);
                    break;
                case ArmorSlot.Chest:
                    BuildChest(Group(slot, pieces), color);
                    break;
                case ArmorSlot.Legs:
                    BuildLegs(pieces, color);
                    break;
                default:
                    BuildBoots(pieces, color);
                    break;
            }
        }

        // ---------- Clothing (1 to 2 cm off the body) ----------

        private void BuildTunic()
        {
            // A short tunic from the hips to the belt, flaring a little at the hem; the hem has a border in the player's colour.
            Shell(_clothes, "Tunic", 0.03f, 0.47f, y => 0.014f + 0.05f * Mathf.Pow(1f - Mathf.Clamp01((y - 0.03f) / 0.44f), 2.4f),
                _creamMaterial, 0.5f, false, true);
            Shell(_clothes, "Tunic Hem", 0.03f, 0.1f, y => 0.0185f + 0.05f * Mathf.Pow(1f - Mathf.Clamp01((y - 0.03f) / 0.44f), 2.4f),
                _trimMaterial, 1f, false, false);
        }

        private void BuildBelt()
        {
            Shell(_clothes, "Belt", 0.43f, 0.5f, y => 0.024f, _leatherMaterial, 1f, false, false);
            Vector3 buckle = BeanShape.SurfacePoint(0f, 0.465f, 0.028f);
            BeanRig.Part(PrimitiveType.Cube, _clothes, buckle, Quaternion.LookRotation(BeanShape.SurfaceNormal(0f, 0.465f)),
                new Vector3(0.075f, 0.06f, 0.022f), _goldMaterial, false);

            // The pouch hangs on the back left of the belt, facing outward.
            const float angle = -128f;
            Vector3 normal = BeanShape.SurfaceNormal(angle, 0.37f);
            Quaternion facing = Quaternion.LookRotation(normal);
            Vector3 point = BeanShape.SurfacePoint(angle, 0.37f, 0.045f);
            BeanRig.Part(PrimitiveType.Cube, _clothes, point, facing, new Vector3(0.11f, 0.12f, 0.06f), _leatherMaterial, true);
            BeanRig.Part(PrimitiveType.Cube, _clothes, point + Vector3.up * 0.052f + normal * 0.006f, facing,
                new Vector3(0.115f, 0.032f, 0.066f), _goldMaterial, false);
        }

        // A short cape from the shoulders, 5 cm off the back (outside the armor), flaring at the hem.
        private void BuildCape()
        {
            float top = 1.17f * BeanShape.HeightScale;
            Vector3 pivot = BeanShape.SurfacePoint(180f, top, 0.05f);
            _cape = new GameObject("Cape").transform;
            _cape.SetParent(_clothes, false);
            _cape.localPosition = pivot;
            Mesh mesh = BeanShape.BuildPatch("Cape", 152f, 208f, 0.55f, top,
                y => 0.045f + 0.03f * Mathf.Pow(1f - Mathf.Clamp01((y - 0.55f) / (top - 0.55f)), 1.6f), pivot, 0.16f);
            GameObject sheet = new GameObject("Cape Sheet");
            sheet.transform.SetParent(_cape, false);
            sheet.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = sheet.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _capeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            BeanRig.Part(PrimitiveType.Sphere, _cape, new Vector3(0.1f, -0.01f, 0.04f), Quaternion.identity, Vector3.one * 0.05f,
                _goldMaterial, false);
            BeanRig.Part(PrimitiveType.Sphere, _cape, new Vector3(-0.1f, -0.01f, 0.04f), Quaternion.identity, Vector3.one * 0.05f,
                _goldMaterial, false);
        }

        // ---------- Armor (3 cm off the body) ----------

        // A full helm: it covers the head down to the chin with only a dark eye slit and a nose ridge, a crest on top.
        private void BuildHelmet(Transform root, Color color)
        {
            Material main = Make(color * 1.12f, "Helmet", false);
            Material dark = Make(color * 0.55f, "Helmet Trim", false);
            Material plume = Make(Crimson, "Plume", false);
            float h = BeanShape.Height;
            Shell(root, "Helm", h * 0.62f, h, y => 0.026f, main, 0.5f, true, false);
            Shell(root, "Helm Rim", h * 0.62f, h * 0.62f + 0.035f, y => 0.032f, dark, 1f, false, false);
            float eyeY = h * 0.745f;
            for (int i = -1; i <= 1; i += 2)
            {
                float angle = i * 17f;
                Vector3 point = BeanShape.SurfacePoint(angle, eyeY, 0.03f);
                BeanRig.Part(PrimitiveType.Cube, root, point, Quaternion.LookRotation(BeanShape.SurfaceNormal(angle, eyeY)),
                    new Vector3(0.17f, 0.05f, 0.03f), dark, false);
            }
            Vector3 nose = BeanShape.SurfacePoint(0f, h * 0.7f, 0.034f);
            BeanRig.Part(PrimitiveType.Cube, root, nose, Quaternion.identity, new Vector3(0.05f, h * 0.17f, 0.03f), dark, true);
            BeanRig.Part(PrimitiveType.Sphere, root, new Vector3(0f, h + 0.005f, 0f), Quaternion.identity,
                new Vector3(0.07f, 0.04f, 0.07f), dark, true);
            BeanRig.Part(PrimitiveType.Capsule, root, new Vector3(0f, h + 0.05f, -0.01f),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(0.035f, 0.09f, 0.12f), plume, true);
        }

        private void BuildChest(Transform root, Color color)
        {
            Material main = Make(color, "Chestplate", false);
            Material dark = Make(color * 0.7f, "Chestplate Trim", false);
            Shell(root, "Plate", 0.5f, BeanShape.Height * 0.62f - 0.005f, y => 0.024f, main, 0.45f, true, true);
            Shell(root, "Plate Edge", 0.5f, 0.56f, y => 0.028f, dark, 1f, false, false);
            for (int side = 0; side < 2; side++)
            {
                Vector3 shoulder = BeanRig.ShoulderOffset(side);
                BeanRig.Part(PrimitiveType.Sphere, root, shoulder + new Vector3(side == BeanRig.Right ? 0.01f : -0.01f, 0.02f, 0f),
                    Quaternion.identity, new Vector3(0.125f, 0.11f, 0.125f), dark, true);
            }
        }

        // Leg armor is a child of the leg that wears it (boots: of the ankle and the leg), so it swings with it.
        private void BuildLegs(List<GameObject> pieces, Color color)
        {
            Material main = Make(color * 0.85f, "Leggings", false);
            const float top = 0.045f;
            const float bottom = -0.165f;
            float radius = (BeanRig.LegRadius + 0.02f) * 2f;
            for (int side = 0; side < 2; side++)
            {
                pieces.Add(BeanRig.Part(PrimitiveType.Capsule, _rig.Legs[side], new Vector3(0f, (top + bottom) * 0.5f, 0f),
                    Quaternion.identity, new Vector3(radius, (top - bottom) * 0.5f, radius), main, true).gameObject);
            }
        }

        private void BuildBoots(List<GameObject> pieces, Color color)
        {
            Material main = Make(color * 0.75f, "Boots", false);
            float radius = (BeanRig.LegRadius + 0.024f) * 2f;
            for (int side = 0; side < 2; side++)
            {
                pieces.Add(BeanRig.Part(PrimitiveType.Sphere, _rig.Ankles[side], new Vector3(0f, -0.04f, 0.045f), Quaternion.identity,
                    new Vector3(0.21f, 0.125f, 0.3f), main, true).gameObject);
                pieces.Add(BeanRig.Part(PrimitiveType.Cylinder, _rig.Legs[side], new Vector3(0f, -0.205f, 0f), Quaternion.identity,
                    new Vector3(radius, 0.045f, radius), main, true).gameObject);
            }
        }

        private Transform Group(ArmorSlot slot, List<GameObject> pieces)
        {
            Transform root = new GameObject(slot + " Armor").transform;
            root.SetParent(_rig.Body, false);
            pieces.Add(root.gameObject);
            return root;
        }

        private static Color ArmorColor(ItemDefinition item)
        {
            WeaponShapePart[] parts = item.WornShape;
            if (parts == null || parts.Length == 0)
            {
                return ArmorLeather;
            }

            Color sum = Color.black;
            foreach (WeaponShapePart part in parts)
            {
                sum += part.Color;
            }

            Color average = sum / parts.Length;
            average.a = 1f;
            return average.maxColorComponent < 0.05f ? ArmorLeather : average;
        }

        // Darker than the body and pulled toward crimson, so the cape stands out from the back.
        private static Color CapeColor(Color seat)
        {
            return Color.Lerp(seat * 0.55f, Crimson * 0.8f, 0.4f);
        }

        private static Material Make(Color color, string name, bool doubleSided)
        {
            Material material = StylizedShader.Make(color, name + " (runtime)");
            StylizedShader.Tune(material, 0.3f, 0.3f);
            if (doubleSided)
            {
                material.SetFloat("_Cull", 0f);
            }

            return material;
        }

        private static void Shell(Transform parent, string name, float y0, float y1, System.Func<float, float> offset,
            Material material, float edgeShare, bool blendBottom, bool blendTop)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = BeanShape.BuildShell(name, y0, y1, offset, edgeShare, blendBottom, blendTop);
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
