using System.Collections.Generic;
using System.IO;
using SurvivalGame.World;
using UnityEditor;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// KLEOS > Art > Apply Stylized Shading: switches every solid (opaque) URP Lit / Simple Lit material of the project
    /// to KLEOS/Stylized Lit, keeping colour, texture and glow (the property names match), and sets per-material
    /// highlight and painterly amounts (marble and metal shine a little, cloth and plaster not at all).
    /// See-through materials (water, smoke, glows) are left alone. "Revert" switches them back to URP Lit.
    /// </summary>
    public static class StylizedShadingTool
    {
        private const string Root = "Assets/_Project";

        // Name fragments -> (smoothness, painterly drift, rim). First match wins.
        private static readonly (string part, float smooth, float paint, float rim)[] Tuning =
        {
            ("Marble", 0.42f, 0.35f, 0.5f),
            ("Bronze", 0.55f, 0.25f, 0.5f),
            ("Iron", 0.5f, 0.2f, 0.5f),
            ("Sword", 0.6f, 0.15f, 0.5f),
            ("Gold", 0.6f, 0.2f, 0.5f),
            ("Arrow", 0.2f, 0.1f, 0.4f),
            ("Player", 0.15f, 0.0f, 0.9f),
            ("Cloth", 0.05f, 0.15f, 0.7f),
            ("Dummy", 0.1f, 0.2f, 0.6f),
            ("Satyr", 0.1f, 0.1f, 0.8f),
            ("Bone", 0.15f, 0.15f, 0.8f),
            ("Merchant", 0.1f, 0.2f, 0.6f),
            ("Leaves", 0.05f, 0.6f, 0.5f),
            ("Laurel", 0.05f, 0.6f, 0.5f),
            ("Cypress", 0.05f, 0.6f, 0.5f),
            ("Crop", 0.05f, 0.6f, 0.4f),
            ("Hay", 0.05f, 0.6f, 0.4f),
            ("Thatch", 0.05f, 0.6f, 0.4f),
        };

        [MenuItem("KLEOS/Art/Apply Stylized Shading")]
        public static void Apply()
        {
            int changed = 0;
            Shader stylized = Shader.Find(StylizedShader.Name);
            if (stylized == null)
            {
                Debug.LogError("[Art] KLEOS/Stylized Lit not found.");
                return;
            }

            foreach (Material material in Materials())
            {
                string shader = material.shader.name;
                bool lit = shader == "Universal Render Pipeline/Lit" || shader == "Universal Render Pipeline/Simple Lit";
                if (!lit || IsTransparent(material))
                {
                    continue;
                }

                Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
                Texture texture = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;
                Color emission = material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.black;
                bool glows = material.IsKeywordEnabled("_EMISSION") && emission.maxColorComponent > 0.001f;
                bool clip = material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") > 0.5f;
                material.shader = stylized;
                material.SetColor("_BaseColor", color);
                material.SetTexture("_BaseMap", texture);
                material.SetColor("_EmissionColor", glows ? emission : Color.black);
                if (glows)
                {
                    GlowMaterial.Apply(material, emission);
                }

                material.SetFloat("_AlphaClip", clip ? 1f : 0f);
                if (clip) material.EnableKeyword("_ALPHATEST_ON"); else material.DisableKeyword("_ALPHATEST_ON");
                (float smooth, float paint, float rim) = TuningFor(material.name);
                material.SetFloat("_Smoothness", smooth);
                material.SetFloat("_Paint", paint);
                material.SetFloat("_Rim", rim);
                material.SetFloat("_TopLight", 0.5f);
                EditorUtility.SetDirty(material);
                changed++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Art] Stylized shading applied to {changed} materials.");
        }

        // Material name -> (painted surface in Resources/Art/Surfaces, tile in metres, strength). Exact names.
        private static readonly (string material, string surface, float tile, float strength)[] Surfaces =
        {
            ("Limestone", "ashlar", 2.4f, 0.9f),
            ("TunnelStone", "ashlar", 3.2f, 0.85f),
            ("Obstacle", "ashlar", 2.6f, 0.8f),
            ("MapStone", "ashlar", 2.4f, 0.8f),
            ("MapStoneDark", "ashlar", 2.4f, 0.8f),
            ("Marble", "marble", 3.0f, 0.7f),
            ("Plaster", "plaster", 4.0f, 0.8f),
            ("Ochre", "plaster", 4.0f, 0.8f),
            ("Terracotta", "roof_tiles", 2.2f, 0.85f),
            ("Thatch", "thatch", 2.0f, 0.9f),
            ("Hay", "thatch", 1.5f, 0.7f),
            ("Wood", "planks", 1.6f, 0.75f),
            ("MerchantWood", "planks", 1.2f, 0.75f),
            ("MapWood", "planks", 1.6f, 0.75f),
            ("Chest", "planks", 0.9f, 0.6f),
            ("Fence", "rough_stone", 2.2f, 0.8f),
            ("Barn", "mudbrick", 2.0f, 0.8f),
            ("KilnClay", "mudbrick", 2.0f, 0.7f),
            ("Boulder", "rough_stone", 4.5f, 0.7f),
            ("MapRock", "rough_stone", 4.5f, 0.7f),
        };

        /// <summary>
        /// KLEOS > Art > Apply Building Surfaces: gives the building materials their painted pattern (stone courses,
        /// plaster, roof tiles, thatch, planks, mudbrick) in world space. Run Paint Building Surfaces first (it does
        /// it for you if the textures are missing). A final texture at Replace/Textures/tex_surface_&lt;name&gt; is used
        /// in place of the painted stand-in when the game starts (World/SurfaceTextures).
        /// </summary>
        [MenuItem("KLEOS/Art/Apply Building Surfaces")]
        public static void ApplySurfaces()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(PaintedTextureTool.SurfaceFolder + "/ashlar.png") == null)
            {
                PaintedTextureTool.PaintSurfaces();
            }

            int changed = 0;
            foreach (Material material in Materials())
            {
                if (material.shader.name != StylizedShader.Name)
                {
                    continue;
                }

                bool found = false;
                foreach ((string name, string surface, float tile, float strength) in Surfaces)
                {
                    if (material.name != name)
                    {
                        continue;
                    }

                    Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PaintedTextureTool.SurfaceFolder}/{surface}.png");
                    material.SetTexture("_WorldMap", texture);
                    material.SetFloat("_WorldTile", tile);
                    material.SetFloat("_WorldStrength", strength);
                    material.SetFloat("_UseWorldMap", 1f);
                    material.EnableKeyword("_WORLD_MAP");
                    found = true;
                    changed++;
                }

                if (!found && material.IsKeywordEnabled("_WORLD_MAP"))
                {
                    material.SetFloat("_UseWorldMap", 0f);
                    material.DisableKeyword("_WORLD_MAP");
                }

                EditorUtility.SetDirty(material);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Art] Building surfaces applied to {changed} materials.");
        }

        [MenuItem("KLEOS/Art/Revert Stylized Shading to URP Lit")]
        public static void Revert()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            int changed = 0;
            foreach (Material material in Materials())
            {
                if (material.shader.name != StylizedShader.Name)
                {
                    continue;
                }

                Color emission = material.GetColor("_EmissionColor");
                material.shader = lit;
                if (emission.maxColorComponent > 0.001f)
                {
                    GlowMaterial.Apply(material, emission);
                }

                EditorUtility.SetDirty(material);
                changed++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Art] {changed} materials back on URP Lit.");
        }

        private static IEnumerable<Material> Materials()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/Resources/Replace/"))
                {
                    continue;
                }

                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material != null)
                {
                    yield return material;
                }
            }
        }

        private static bool IsTransparent(Material material)
        {
            return material.HasProperty("_Surface") && material.GetFloat("_Surface") > 0.5f ||
                   material.renderQueue >= 2450 && !(material.HasProperty("_AlphaClip") && material.GetFloat("_AlphaClip") > 0.5f);
        }

        private static (float, float, float) TuningFor(string name)
        {
            foreach ((string part, float smooth, float paint, float rim) in Tuning)
            {
                if (name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return (smooth, paint, rim);
                }
            }

            return (0.08f, 0.55f, 0.45f);
        }
    }
}
