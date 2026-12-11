using UnityEngine;
using UnityEngine.Rendering;

namespace SurvivalGame.World
{
    /// <summary>
    /// URP's unlit particle material set up in code: see-through (alpha blended) or glowing (additive), optionally
    /// with a soft round dot texture. Shared by rain, ambient life (fireflies, pollen, birds) and other effects.
    /// </summary>
    public static class ParticleMaterials
    {
        private static Texture2D _dot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _dot = null;
        }

        public static Material Transparent(Texture texture = null)
        {
            return Make(false, texture);
        }

        public static Material Additive(Texture texture = null)
        {
            return Make(true, texture);
        }

        /// <summary>A soft white dot with a bright centre (fireflies, motes, pollen).</summary>
        public static Texture2D SoftDot
        {
            get
            {
                if (_dot != null)
                {
                    return _dot;
                }

                const int size = 32;
                _dot = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Soft Dot" };
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size, size) * 0.5f) / (size * 0.5f);
                        float a = Mathf.Clamp01(1f - d);
                        _dot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                    }
                }

                _dot.Apply();
                return _dot;
            }
        }

        private static Material Make(bool additive, Texture texture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                return new Material(Shader.Find("Sprites/Default"));
            }

            Material material = new Material(shader);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive)
            {
                material.EnableKeyword("_BLENDMODE_ADD");
            }

            if (texture != null)
            {
                material.SetTexture("_BaseMap", texture);
            }

            material.renderQueue = 3000;
            return material;
        }
    }
}
