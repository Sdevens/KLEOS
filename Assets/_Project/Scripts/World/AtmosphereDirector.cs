using SurvivalGame.Trials;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SurvivalGame.World
{
    /// <summary>Where the camera is, for the look of the picture.</summary>
    public enum AtmosphereArea
    {
        Outskirts,
        City,
        Colosseum,
        Tunnel,
    }

    /// <summary>
    /// The mood of the picture on every computer (looks only, ART_DIRECTION.md section 2). Builds one global
    /// post-processing volume in code (tonemapping, bloom, colour grading, white balance, split toning, vignette) and
    /// sets it every frame from the time of day and weather (<see cref="SkyVisuals"/>), blended by the area the camera
    /// is in (outskirts, city, colosseum, tunnels). Also sets the distance fog from the sky's horizon colour, the shared
    /// shader values of KLEOS/Stylized Lit (shadow tint, rim light, wind, painterly scale), and turns post-processing
    /// and anti-aliasing on for the main camera. Created at startup, no scene wiring.
    /// </summary>
    public class AtmosphereDirector : MonoBehaviour
    {
        private static readonly int ShadowTintId = Shader.PropertyToID("_KleosShadowTint");
        private static readonly int RimId = Shader.PropertyToID("_KleosRimColor");
        private static readonly int WindId = Shader.PropertyToID("_KleosWind");
        private static readonly int PaintScaleId = Shader.PropertyToID("_KleosPaintScale");

        private const float CityRadius = 400f;
        private const float ColosseumRadius = 122f;
        private const float TunnelDepth = -120f;

        private static AtmosphereDirector _instance;

        private VolumeProfile _profile;
        private Tonemapping _tonemapping;
        private Bloom _bloom;
        private ColorAdjustments _color;
        private WhiteBalance _white;
        private SplitToning _split;
        private Vignette _vignette;
        private Camera _preparedCamera;

        // Smoothed area weights.
        private float _city;
        private float _colosseum;
        private float _tunnel;

        /// <summary>The area the camera is in now.</summary>
        public static AtmosphereArea Area { get; private set; }

        /// <summary>The wind now: direction on the ground (x, z) and strength (shared with grass, trees, sound).</summary>
        public static Vector3 Wind { get; private set; } = new Vector3(0.8f, 0f, 0.6f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject go = new GameObject("Atmosphere");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<AtmosphereDirector>();
        }

        private void OnEnable()
        {
            SurvivalGame.Graphics.GraphicsQuality.Changed += HandleQualityChanged;
        }

        private void OnDisable()
        {
            SurvivalGame.Graphics.GraphicsQuality.Changed -= HandleQualityChanged;
        }

        private void HandleQualityChanged()
        {
            _preparedCamera = null;
        }

        private void Awake()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "KLEOS Atmosphere (runtime)";
            _tonemapping = _profile.Add<Tonemapping>(true);
            _tonemapping.mode.value = TonemappingMode.Neutral;
            _bloom = _profile.Add<Bloom>(true);
            _bloom.highQualityFiltering.value = false;
            _color = _profile.Add<ColorAdjustments>(true);
            _white = _profile.Add<WhiteBalance>(true);
            _split = _profile.Add<SplitToning>(true);
            _vignette = _profile.Add<Vignette>(true);
            _vignette.smoothness.value = 0.45f;

            Volume volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50f;
            volume.sharedProfile = _profile;

            // Night fill: a soft cool light that follows the camera so characters and items close by never sink
            // into black (ART_DIRECTION.md: night must stay readable). No shadows, small range.
            GameObject fill = new GameObject("Night Fill Light");
            fill.transform.SetParent(transform, false);
            _fill = fill.AddComponent<Light>();
            _fill.type = LightType.Point;
            _fill.range = 16f;
            _fill.color = SkyVisuals.Hex(0xB8C8FF);
            _fill.shadows = LightShadows.None;
            _fill.intensity = 0f;
        }

        [SerializeField] private float _nightFill = 1.6f;
        private Light _fill;

        private void LateUpdate()
        {
            Camera view = ViewCamera.Current;
            PrepareCamera(view);
            Vector3 at = view != null ? view.transform.position : Vector3.zero;
            UpdateArea(at);

            float day = SkyVisuals.Daylight;
            float night = 1f - day;
            float golden = SkyVisuals.Golden;
            float drama = SkyVisuals.Drama;
            float storm = SkyClock.StormStrength;
            float flash = SkyVisuals.FlashNow;
            float open = 1f - _tunnel;

            // Grade (ART_DIRECTION.md section 2): clean bright days, warm golden hours, cool readable nights.
            _color.postExposure.value = 0.1f + night * 0.45f * open + storm * 0.15f - _tunnel * 0.05f + flash * 0.4f;
            _color.contrast.value = 8f + _colosseum * 10f + drama * 8f - storm * 8f;
            _color.saturation.value = 10f - night * 10f - storm * 28f + drama * 12f + _tunnel * 4f;
            _color.colorFilter.value = Color.Lerp(Color.white, new Color(1f, 0.93f, 0.85f), golden * 0.45f * open + drama * 0.2f);
            _white.temperature.value = 4f + golden * 12f * open - night * 14f * open + _city * 4f + _tunnel * 14f - storm * 5f + drama * 6f;
            _white.tint.value = golden * 4f * open + drama * 4f;
            _split.shadows.value = Color.Lerp(SkyVisuals.Hex(0x3B4466), SkyVisuals.Hex(0x2A2F55), night);
            _split.highlights.value = Color.Lerp(SkyVisuals.Hex(0xFFE9C9), SkyVisuals.Hex(0xFFC98A), golden * 0.7f + _tunnel * 0.5f);
            _split.balance.value = -10f;

            _bloom.active = SurvivalGame.Graphics.GraphicsQuality.PostEffects;
            _bloom.threshold.value = Mathf.Lerp(1.0f, 0.85f, night);
            _bloom.intensity.value = 0.3f + night * 0.35f + drama * 0.35f + _tunnel * 0.3f + golden * 0.15f;
            _bloom.scatter.value = 0.7f;
            _bloom.tint.value = Color.Lerp(Color.white, SkyVisuals.Hex(0xFFD9A8), golden * 0.6f + _tunnel * 0.5f);

            _vignette.intensity.value = 0.15f + _colosseum * 0.12f + _tunnel * 0.2f + drama * 0.08f + storm * 0.06f;
            _vignette.color.value = Color.Lerp(SkyVisuals.Hex(0x1A1830), SkyVisuals.Hex(0x0E0A08), _tunnel);

            UpdateFog(day, golden, storm);
            UpdateShaderGlobals(night, golden, storm);

            float fill = Mathf.Clamp01(night * 1.3f - 0.3f) * open;
            _fill.enabled = fill > 0.01f && view != null;
            if (_fill.enabled)
            {
                _fill.transform.position = view.transform.position + view.transform.up * 1.5f - view.transform.forward * 1f;
                _fill.intensity = fill * _nightFill;
            }
        }

        private void UpdateArea(Vector3 at)
        {
            float r = new Vector2(at.x, at.z).magnitude;
            bool tunnel = at.y < TunnelDepth;
            if (!tunnel)
            {
                foreach (Tunnel candidate in Tunnel.All)
                {
                    if (candidate != null && candidate.SpaceOf(at) != 0)
                    {
                        tunnel = true;
                        break;
                    }
                }
            }

            bool cityLoaded = UnityEngine.SceneManagement.SceneManager.GetSceneByName("City").isLoaded;
            Area = tunnel ? AtmosphereArea.Tunnel
                : cityLoaded && r < ColosseumRadius ? AtmosphereArea.Colosseum
                : r < CityRadius ? AtmosphereArea.City
                : AtmosphereArea.Outskirts;

            float step = Time.unscaledDeltaTime * 0.8f;
            _tunnel = Mathf.MoveTowards(_tunnel, Area == AtmosphereArea.Tunnel ? 1f : 0f, step * 2f);
            _colosseum = Mathf.MoveTowards(_colosseum, Area == AtmosphereArea.Colosseum ? 1f : 0f, step);
            _city = Mathf.MoveTowards(_city, Area == AtmosphereArea.City || Area == AtmosphereArea.Colosseum ? 1f : 0f, step);
        }

        // Haze that shows depth across the island and toward the sea, never a wall: about a third at 600 m by day.
        private void UpdateFog(float day, float golden, float storm)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            Color open = Color.Lerp(SkyVisuals.Horizon, SkyVisuals.Zenith, 0.22f);
            open = Color.Lerp(open, open * 0.75f, 1f - day);
            Color cave = SkyVisuals.Hex(0x1E1710);
            RenderSettings.fogColor = Color.Lerp(open, cave, _tunnel);
            float density = Mathf.Lerp(0.00095f, 0.0013f, golden) + (1f - day) * 0.0002f + _city * 0.0002f;
            density = Mathf.Lerp(density, 0.0032f, storm);
            RenderSettings.fogDensity = Mathf.Lerp(density, 0.028f, _tunnel);
        }

        private void UpdateShaderGlobals(float night, float golden, float storm)
        {
            Shader.SetGlobalVector(ShadowTintId, Color.Lerp(new Color(0.78f, 0.84f, 1.1f, 0.7f), new Color(0.82f, 0.86f, 1.15f, 0.5f), night));
            Color rim = Color.Lerp(SkyVisuals.Zenith * 0.7f + Color.white * 0.15f, SkyVisuals.Hex(0xFFB070), golden * 0.6f);
            rim.a = Mathf.Lerp(0.45f, 0.85f, night) * (1f - storm * 0.3f);
            Shader.SetGlobalVector(RimId, rim);
            Vector2 direction = new Vector2(0.8f, 0.6f).normalized;
            float strength = 0.35f + 0.15f * Mathf.Sin(Time.time * 0.13f) + storm * 0.9f;
            Wind = new Vector3(direction.x, strength, direction.y);
            Shader.SetGlobalVector(WindId, new Vector4(direction.x, direction.y, strength, Time.time));
            Shader.SetGlobalFloat(PaintScaleId, 7f);
        }

        // Post-processing and anti-aliasing on the camera that shows the game (it changes when scenes load).
        private void PrepareCamera(Camera view)
        {
            if (view == null || view == _preparedCamera)
            {
                return;
            }

            _preparedCamera = view;
            UniversalAdditionalCameraData data = view.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            int aa = SurvivalGame.Graphics.GraphicsQuality.Current.AntiAliasing;
            data.antialiasing = aa == 1 ? AntialiasingMode.FastApproximateAntialiasing
                : aa == 2 ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
            data.antialiasingQuality = AntialiasingQuality.Medium;
            view.allowMSAA = aa == 3;
            view.farClipPlane = Mathf.Max(view.farClipPlane, 4000f);
        }
    }
}
