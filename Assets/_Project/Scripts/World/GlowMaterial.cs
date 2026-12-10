using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// The one correct way to make a URP Lit material glow. URP keeps the `_EMISSION` keyword only when the
    /// material's global illumination mode says it emits (Realtime or Baked). Whenever Unity checks a material (the
    /// inspector, a re-import, a URP upgrade) it switches emission off for any material left on "None" or "emissive
    /// is black", which is how glowing materials used to lose their glow on their own. Use this for every glowing
    /// material, in builders and at runtime.
    /// </summary>
    public static class GlowMaterial
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>Makes a material glow with this emission colour (already multiplied by its strength).</summary>
        public static void Apply(Material material, Color emission)
        {
            if (material == null)
            {
                return;
            }

            material.SetColor(EmissionColorId, emission);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        /// <summary>
        /// True when a material has a real emission colour but a global illumination mode that makes URP switch the
        /// glow off (the old mistake). Used by the repair tool.
        /// </summary>
        public static bool NeedsRepair(Material material)
        {
            if (material == null || !material.HasProperty(EmissionColorId))
            {
                return false;
            }

            bool emits = material.GetColor(EmissionColorId).maxColorComponent > 0.001f;
            MaterialGlobalIlluminationFlags flags = material.globalIlluminationFlags;
            bool kept = (flags & (MaterialGlobalIlluminationFlags.RealtimeEmissive | MaterialGlobalIlluminationFlags.BakedEmissive)) != 0 &&
                (flags & MaterialGlobalIlluminationFlags.EmissiveIsBlack) == 0;
            return emits && (!kept || !material.IsKeywordEnabled("_EMISSION"));
        }
    }
}
