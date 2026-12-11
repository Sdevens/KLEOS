using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// The world's shader, <c>KLEOS/Stylized Lit</c> (ART_DIRECTION.md section 3), for any code that makes a solid
    /// material. Falls back to URP Lit if the shader is missing. Property names match URP Lit (_BaseColor, _BaseMap,
    /// _EmissionColor, _Smoothness, _Metallic), so <c>material.color</c> and <see cref="GlowMaterial"/> work as before.
    /// </summary>
    public static class StylizedShader
    {
        public const string Name = "KLEOS/Stylized Lit";

        public static Shader Find()
        {
            return Shader.Find(Name) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        }

        /// <summary>A new solid material of this colour.</summary>
        public static Material Make(Color color, string name = null)
        {
            Material material = new Material(Find()) { color = color };
            if (name != null)
            {
                material.name = name;
            }

            return material;
        }

        /// <summary>Sets the stylized extras (ignored by other shaders).</summary>
        public static void Tune(Material material, float smoothness, float paint = 0.5f, float wind = 0f)
        {
            if (material == null)
            {
                return;
            }

            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Paint", paint);
            material.SetFloat("_Wind", wind);
        }
    }
}
