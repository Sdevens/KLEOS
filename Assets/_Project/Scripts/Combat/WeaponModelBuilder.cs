using System.Collections.Generic;
using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Builds gray-box models out of cubes, cylinders and spheres from the data in a weapon or an
    /// item. Everything uses one shared plain material (Resources/GrayBox) tinted per piece. When
    /// real models exist, only this class needs to change.
    /// </summary>
    public static class WeaponModelBuilder
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private static Material _material;

        /// <summary>The shared plain material.</summary>
        public static Material Material
        {
            get
            {
                if (_material == null)
                {
                    _material = Resources.Load<Material>("GrayBox");
                }

                return _material;
            }
        }

        // The project keeps statics between presses of Play, so forget the material by hand.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _material = null;
        }

        /// <summary>
        /// Builds a weapon's model under a parent. The root's forward is along the blade, with the
        /// grip at the root. Pieces marked as the blade are returned so they can glow.
        /// </summary>
        public static Transform BuildWeapon(MeleeWeapon weapon, Transform parent, List<Renderer> blades)
        {
            Transform root = Build(weapon != null ? weapon.Shape : null, parent, weapon != null ? weapon.name : "Weapon", blades);
            if (weapon != null)
            {
                // Bigger by the reach bonus, about the grip.
                root.localScale = Vector3.one * weapon.VisualScale;
            }

            return root;
        }

        /// <summary>Builds the model of any item: a weapon's shape, or an armor piece's worn shape.</summary>
        public static Transform BuildItem(ItemDefinition item, Transform parent)
        {
            if (item == null)
            {
                return null;
            }

            WeaponShapePart[] parts = item.MeleeWeapon != null && item.MeleeWeapon.Shape != null &&
                item.MeleeWeapon.Shape.Length > 0 ? item.MeleeWeapon.Shape : item.WornShape;
            return Build(parts, parent, item.DisplayName, null);
        }

        public static Transform Build(WeaponShapePart[] parts, Transform parent, string name, List<Renderer> blades)
        {
            Transform root = new GameObject(name + " Model").transform;
            root.SetParent(parent, false);
            if (parts == null)
            {
                return root;
            }

            foreach (WeaponShapePart part in parts)
            {
                Renderer renderer = CreatePart(part.Shape, root, part.Position, Quaternion.Euler(part.Euler),
                    part.Scale == Vector3.zero ? Vector3.one * 0.1f : part.Scale, part.Color);
                if (part.IsBlade && blades != null)
                {
                    blades.Add(renderer);
                }
            }

            return root;
        }

        /// <summary>One tinted gray-box piece with its collider removed, so it never blocks anything.</summary>
        public static Renderer CreatePart(PrimitiveType shape, Transform parent, Vector3 position,
            Quaternion rotation, Vector3 scale, Color color)
        {
            GameObject piece = SurvivalGame.World.Primitives.Create(shape);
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
            renderer.sharedMaterial = Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Tint(renderer, color);
            return renderer;
        }

        public static void Tint(Renderer renderer, Color color)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor(BaseColor, color);
            renderer.SetPropertyBlock(block);
        }
    }
}
