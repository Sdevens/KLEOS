using System.Collections.Generic;
using SurvivalGame.Placeholders;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// Materials for the architecture kit, made once at runtime from the world's own materials so the kit carries the
    /// same painted surfaces (marble, plaster, terracotta): <see cref="Kit"/> adds vertex colour (the kit's weathering),
    /// <see cref="Styled"/> tints a place's existing buildings (soot in Kaminos, whitewash in Sitaria), plus bronze,
    /// gold, embers and the mosaic.
    /// </summary>
    public static class KitMaterials
    {
        private static readonly Dictionary<(Material, string), Material> Variants = new Dictionary<(Material, string), Material>();
        private static Material _bronze;
        private static Material _gold;
        private static Material _embers;
        private static Material _mosaic;
        private static Material _stone;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Variants.Clear();
            _bronze = _gold = _embers = _mosaic = _stone = null;
        }

        /// <summary>A copy of a world material that also reads the kit's vertex colour, optionally tinted.</summary>
        public static Material Kit(Material source, Color tint, string key = "")
        {
            source = source != null ? source : Stone;
            if (Variants.TryGetValue((source, "kit" + key), out Material material))
            {
                return material;
            }

            material = new Material(source) { name = $"{source.name} (kit{key})" };
            material.color = source.color * tint;
            material.EnableKeyword("_VERTEX_ALBEDO");
            material.SetFloat("_VertexAlbedo", 1f);
            Variants[(source, "kit" + key)] = material;
            return material;
        }

        /// <summary>A tinted copy of a world material for one place's existing buildings (no vertex colour).</summary>
        public static Material Styled(Material source, Color tint, string key)
        {
            if (Variants.TryGetValue((source, key), out Material material))
            {
                return material;
            }

            material = new Material(source) { name = $"{source.name} ({key})" };
            material.color = source.color * tint;
            Variants[(source, key)] = material;
            return material;
        }

        /// <summary>Plain limestone, when a piece has no material of its own to copy.</summary>
        public static Material Stone => _stone != null ? _stone : _stone = Made(new Color(0.83f, 0.78f, 0.68f), "Kit Stone", 0.1f);

        public static Material Bronze => _bronze != null ? _bronze : _bronze = Made(new Color(0.55f, 0.36f, 0.2f), "Kit Bronze", 0.55f, 0.6f);

        public static Material Gold => _gold != null ? _gold : _gold = Made(new Color(0.93f, 0.72f, 0.3f), "Kit Gold", 0.65f, 0.75f);

        /// <summary>The glowing coals of braziers and torches; <see cref="NightFires"/> sets the glow each frame.</summary>
        public static Material Embers
        {
            get
            {
                if (_embers == null)
                {
                    _embers = Made(new Color(0.25f, 0.12f, 0.06f), "Kit Embers", 0.1f);
                    GlowMaterial.Apply(_embers, Color.black);
                }

                return _embers;
            }
        }

        /// <summary>Floor mosaic (final art: tex_mosaic, else the painted stand-in).</summary>
        public static Material Mosaic
        {
            get
            {
                if (_mosaic == null)
                {
                    Texture2D texture = Replaceable.Texture("tex_mosaic") ?? Resources.Load<Texture2D>("Art/Surfaces/mosaic");
                    _mosaic = Made(Color.white, "Kit Mosaic", 0.2f);
                    if (texture != null)
                    {
                        _mosaic.SetTexture("_BaseMap", texture);
                        _mosaic.mainTexture = texture;
                    }
                }

                return _mosaic;
            }
        }

        private static Material Made(Color color, string name, float smoothness, float metallic = 0f)
        {
            Material material = StylizedShader.Make(color, name);
            StylizedShader.Tune(material, smoothness, 0.35f);
            material.SetFloat("_Metallic", metallic);
            material.EnableKeyword("_VERTEX_ALBEDO");
            material.SetFloat("_VertexAlbedo", 1f);
            return material;
        }
    }
}
