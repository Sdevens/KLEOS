using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalGame.Graphics
{
    /// <summary>
    /// Graphics quality: four presets (Low, Medium, High, Ultra) and individual options that override them (shadows,
    /// grass, render scale, anti-aliasing, post effects). The first start picks a preset from the hardware
    /// (<see cref="DetectPreset"/>). Settings go into a run-time copy of the project's URP asset, so the asset files
    /// never change (in the editor the original comes back when play mode ends), plus LOD bias, texture quality,
    /// terrain grass (read by <c>World/TerrainLooks</c>) and the game camera's anti-aliasing and bloom (read by
    /// <c>World/AtmosphereDirector</c>).
    /// The menu stores the choices (<c>Menus/GameSettings</c>) and calls <see cref="Apply"/>.
    /// </summary>
    public static class GraphicsQuality
    {
        public const int Low = 0;
        public const int Medium = 1;
        public const int High = 2;
        public const int Ultra = 3;

        public static readonly string[] PresetKeys = { "gfx.low", "gfx.medium", "gfx.high", "gfx.ultra" };

        /// <summary>One full set of values. Levels 0..4 for shadows (off, low, medium, high, ultra) and grass (off..ultra).</summary>
        [Serializable]
        public struct Options
        {
            public int Shadows;
            public int Grass;
            public int RenderScale; // percent
            public int AntiAliasing; // 0 off, 1 FXAA, 2 SMAA, 3 MSAA 4x
            public bool PostEffects;
        }

        public static readonly Options[] Presets =
        {
            new Options { Shadows = 1, Grass = 1, RenderScale = 85, AntiAliasing = 1, PostEffects = false },
            new Options { Shadows = 2, Grass = 2, RenderScale = 100, AntiAliasing = 1, PostEffects = true },
            new Options { Shadows = 3, Grass = 3, RenderScale = 100, AntiAliasing = 2, PostEffects = true },
            new Options { Shadows = 4, Grass = 4, RenderScale = 100, AntiAliasing = 3, PostEffects = true },
        };

        // Shadow levels: distance (m), cascades, main light map size, soft shadows, extra light shadows.
        private static readonly (float distance, int cascades, int map, bool soft, bool extra)[] ShadowLevels =
        {
            (0f, 1, 1024, false, false),
            (70f, 2, 1024, false, false),
            (95f, 2, 2048, true, false),
            (120f, 4, 2048, true, true),
            (150f, 4, 4096, true, true),
        };

        // Grass levels: draw distance (m) and density.
        private static readonly (float distance, float density)[] GrassLevels =
        {
            (0f, 0f), (65f, 0.6f), (85f, 0.8f), (110f, 1f), (140f, 1f),
        };

        public static readonly int[] RenderScales = { 50, 67, 75, 85, 100 };

        private static UniversalRenderPipelineAsset _source;
        private static UniversalRenderPipelineAsset _copy;
        private static Options _current = Presets[High];
        private static int _preset = High;

        /// <summary>Raised after <see cref="Apply"/> (terrains and cameras update themselves).</summary>
        public static event Action Changed;

        public static Options Current => _current;
        public static int Preset => _preset;
        public static float ShadowDistance => ShadowLevels[Mathf.Clamp(_current.Shadows, 0, 4)].distance;
        public static float GrassDistance => GrassLevels[Mathf.Clamp(_current.Grass, 0, 4)].distance;
        public static float GrassDensity => GrassLevels[Mathf.Clamp(_current.Grass, 0, 4)].density;
        public static bool PostEffects => _current.PostEffects;

        /// <summary>
        /// Terrain mesh accuracy in screen pixels (lower = closer to the real ground). The island used 6, which let the
        /// drawn ground sink or rise by a metre or more at mid range, so walls on slopes looked like floating.
        /// </summary>
        public static float TerrainPixelError => _current.Grass >= 4 ? 1f : _current.Grass == 3 ? 2f : _current.Grass == 2 ? 3f : 4f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _copy = null;
            _source = null;
            Changed = null;
        }

        /// <summary>A preset for this computer: graphics memory, shader model and CPU cores.</summary>
        public static int DetectPreset()
        {
            int vram = SystemInfo.graphicsMemorySize;
            int cores = SystemInfo.processorCount;
            bool integrated = SystemInfo.graphicsDeviceName.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0 &&
                              SystemInfo.graphicsDeviceName.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) < 0;
            if (SystemInfo.graphicsShaderLevel < 45 || vram < 2500 || integrated || cores < 4)
            {
                return Low;
            }

            if (vram < 5500 || cores < 6)
            {
                return Medium;
            }

            if (vram < 11000 || cores < 8)
            {
                return High;
            }

            return Ultra;
        }

        /// <summary>The preset's values with any individual choices (values below 0 follow the preset) on top.</summary>
        public static Options Resolve(int preset, int shadows, int grass, int renderScale, int antiAliasing, int postEffects)
        {
            Options o = Presets[Mathf.Clamp(preset, 0, Presets.Length - 1)];
            if (shadows >= 0)
            {
                o.Shadows = Mathf.Clamp(shadows, 0, 4);
            }

            if (grass >= 0)
            {
                o.Grass = Mathf.Clamp(grass, 0, 4);
            }

            if (renderScale > 0)
            {
                o.RenderScale = Mathf.Clamp(renderScale, 50, 100);
            }

            if (antiAliasing >= 0)
            {
                o.AntiAliasing = Mathf.Clamp(antiAliasing, 0, 3);
            }

            if (postEffects >= 0)
            {
                o.PostEffects = postEffects > 0;
            }

            return o;
        }

        public static void Apply(int preset, Options options)
        {
            _preset = Mathf.Clamp(preset, 0, Presets.Length - 1);
            _current = options;
            UniversalRenderPipelineAsset asset = RuntimeAsset();
            if (asset != null)
            {
                (float distance, int cascades, int map, bool soft, bool extra) s = ShadowLevels[Mathf.Clamp(options.Shadows, 0, 4)];
                asset.shadowDistance = Mathf.Max(s.distance, 1f);
                asset.shadowCascadeCount = s.cascades;
                SetField(asset, "m_MainLightShadowmapResolution", s.map);
                SetField(asset, "m_SoftShadowsSupported", s.soft);
                SetField(asset, "m_AdditionalLightShadowsSupported", s.extra);
                SetField(asset, "m_MainLightShadowsSupported", options.Shadows > 0);
                asset.renderScale = Mathf.Clamp(options.RenderScale, 50, 100) / 100f;
                asset.msaaSampleCount = options.AntiAliasing == 3 ? 4 : 1;
            }

            QualitySettings.lodBias = options.Shadows >= 4 ? 2f : options.Shadows <= 1 ? 0.8f : 1.2f;
            QualitySettings.globalTextureMipmapLimit = options.RenderScale < 75 ? 1 : 0;
            QualitySettings.anisotropicFiltering = options.Shadows <= 1 ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;
            Changed?.Invoke();
        }

        /// <summary>A copy of the active URP asset, used as the pipeline from now on (made once).</summary>
        private static UniversalRenderPipelineAsset RuntimeAsset()
        {
            if (_copy != null)
            {
                return _copy;
            }

            _source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_source == null)
            {
                return null;
            }

            _copy = UnityEngine.Object.Instantiate(_source);
            _copy.name = _source.name + " (runtime)";
            QualitySettings.renderPipeline = _copy;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += RestoreInEditor;
#endif
            return _copy;
        }

#if UNITY_EDITOR
        private static void RestoreInEditor(UnityEditor.PlayModeStateChange change)
        {
            if (change != UnityEditor.PlayModeStateChange.ExitingPlayMode)
            {
                return;
            }

            UnityEditor.EditorApplication.playModeStateChanged -= RestoreInEditor;
            if (_source != null && QualitySettings.renderPipeline == _copy)
            {
                QualitySettings.renderPipeline = _source;
            }

            _copy = null;
        }
#endif

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field == null)
            {
                return;
            }

            field.SetValue(target, field.FieldType.IsEnum ? Enum.ToObject(field.FieldType, value) : value);
        }
    }
}
