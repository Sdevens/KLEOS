using SurvivalGame.Trials;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.World
{
    /// <summary>
    /// Draws the time of day and the weather from <see cref="SkyClock"/> on every computer (looks only), following
    /// ART_DIRECTION.md. Paints the sky (<c>KLEOS/Sky</c>: gradient, sun, moon, stars, two cloud layers), moves the
    /// scene's directional light along the sun's path (east to west, high in the south) and after sunset along the
    /// moon's, sets the three-tone ambient light, and in a storm brings dark overcast, rain round the camera and
    /// lightning flashes with thunder. The colours it chose are public (<see cref="Horizon"/>, <see cref="Zenith"/>,
    /// <see cref="Golden"/>, <see cref="Daylight"/>, <see cref="Drama"/>) for the fog, post-processing and the sea
    /// (<see cref="AtmosphereDirector"/>). Created at startup, no scene wiring.
    /// </summary>
    public class SkyVisuals : MonoBehaviour
    {
        private static readonly int ZenithId = Shader.PropertyToID("_SkyZenith");
        private static readonly int HorizonId = Shader.PropertyToID("_SkyHorizon");
        private static readonly int GroundId = Shader.PropertyToID("_SkyGround");
        private static readonly int GlowId = Shader.PropertyToID("_HorizonGlow");
        private static readonly int SunDirId = Shader.PropertyToID("_SunDir");
        private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        private static readonly int SunSizeId = Shader.PropertyToID("_SunSize");
        private static readonly int MoonDirId = Shader.PropertyToID("_MoonDir");
        private static readonly int MoonColorId = Shader.PropertyToID("_MoonColor");
        private static readonly int StarsId = Shader.PropertyToID("_StarStrength");
        private static readonly int CoverId = Shader.PropertyToID("_CloudCover");
        private static readonly int CloudLitId = Shader.PropertyToID("_CloudLit");
        private static readonly int CloudShadeId = Shader.PropertyToID("_CloudShade");
        private static readonly int CloudOffsetId = Shader.PropertyToID("_CloudOffset");
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly int GlobalHorizonId = Shader.PropertyToID("_KleosHorizonColor");
        private static readonly int GlobalZenithId = Shader.PropertyToID("_KleosZenithColor");

        private const float SouthTilt = 28f;
        private const float SunNoon = 1.55f;
        private const float MoonLight = 0.5f;

        // Sky colours by sun height (ART_DIRECTION.md section 1), keyed at sin(elevation) -0.35 .. 0.3.
        private static readonly float[] Keys = { -0.35f, -0.12f, -0.02f, 0.08f, 0.3f };
        private static readonly Color[] ZenithKeys = { Hex(0x141E3D), Hex(0x232B57), Hex(0x4D5A9C), Hex(0x6F8FCB), Hex(0x5E9FD8) };
        private static readonly Color[] HorizonKeys = { Hex(0x2E3F6B), Hex(0x5A4A7A), Hex(0xF2835A), Hex(0xF7B26A), Hex(0xE9EEDB) };
        private static readonly Color[] GlowKeys = { Hex(0x000000), Hex(0xB04E6A), Hex(0xFF7A45), Hex(0xFFB070), Hex(0x000000) };
        private static readonly Color[] CloudLitKeys = { Hex(0x3B4A72), Hex(0x8A6C8E), Hex(0xFFB08A), Hex(0xFFE2BA), Hex(0xFFFFFF) };
        private static readonly Color[] CloudShadeKeys = { Hex(0x1C2546), Hex(0x3E3A66), Hex(0x8E5C78), Hex(0xB59AA6), Hex(0xB9C6DA) };

        private static readonly Color SunWhite = Hex(0xFFF4E0);
        private static readonly Color SunGolden = Hex(0xFFA24D);
        private static readonly Color SunSet = Hex(0xFF7A45);
        private static readonly Color MoonColor = Hex(0xAFC6FF);
        private static readonly Color StormZenith = Hex(0x4A525E);
        private static readonly Color StormHorizon = Hex(0x7A818A);

        private static SkyVisuals _instance;

        private Light _sun;
        private Material _sky;
        private Material _originalSky;
        private ParticleSystem _rain;
        private float _flash;
        private float _nextFlash;
        private float _thunderAt = -1f;
        private Vector2 _cloudDrift;

        /// <summary>The horizon colour of the sky now (fog, sea reflections).</summary>
        public static Color Horizon { get; private set; } = Hex(0xE9EEDB);

        /// <summary>The colour overhead now.</summary>
        public static Color Zenith { get; private set; } = Hex(0x5E9FD8);

        /// <summary>0 night ... 1 full day.</summary>
        public static float Daylight { get; private set; } = 1f;

        /// <summary>1 at sunrise and sunset (golden hour), 0 at noon and midnight.</summary>
        public static float Golden { get; private set; }

        /// <summary>1 when the final trial meets the sunrise or sunset: the most dramatic sky and grade.</summary>
        public static float Drama { get; private set; }

        /// <summary>The direction light comes from now (sun by day, moon by night).</summary>
        public static Vector3 LightFrom { get; private set; } = Vector3.up;

        /// <summary>A lightning flash for a moment (the Zeus challenge's strikes call this too).</summary>
        public static void Flash(float strength = 1f)
        {
            if (_instance != null)
            {
                _instance._flash = Mathf.Max(_instance._flash, strength);
            }
        }

        /// <summary>The current lightning flash, 0..1 (the grade brightens with it).</summary>
        public static float FlashNow => _instance != null ? _instance._flash : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject go = new GameObject("Sky");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SkyVisuals>();
        }

        private void OnEnable()
        {
            SceneManager.activeSceneChanged += HandleSceneChanged;
            Grab();
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= HandleSceneChanged;
        }

        private void HandleSceneChanged(Scene previous, Scene current)
        {
            Grab();
        }

        // The scene's own sun; the sky becomes the painted sky (the scene asset is never changed).
        private void Grab()
        {
            _sun = RenderSettings.sun;
            if (_sun == null)
            {
                foreach (Light light in FindObjectsByType<Light>())
                {
                    if (light.type == LightType.Directional)
                    {
                        _sun = light;
                        break;
                    }
                }
            }

            if (_sun != null)
            {
                _sun.shadows = LightShadows.Soft;
                _sun.shadowStrength = 0.85f;
            }

            if (_sky == null)
            {
                Shader shader = Shader.Find("KLEOS/Sky");
                if (shader != null)
                {
                    _sky = new Material(shader) { name = "KLEOS Sky (runtime)" };
                }
            }

            if (_sky != null && RenderSettings.skybox != _sky)
            {
                _originalSky = RenderSettings.skybox;
                RenderSettings.skybox = _sky;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        }

        private void OnDestroy()
        {
            if (_originalSky != null && RenderSettings.skybox == _sky)
            {
                RenderSettings.skybox = _originalSky;
            }
        }

        private void LateUpdate()
        {
            if (_sun == null || RenderSettings.skybox != _sky)
            {
                Grab();
                if (_sun == null)
                {
                    return;
                }
            }

            float day = SkyClock.TimeOfDay;
            float angle = day * Mathf.PI * 2f;
            float tilt = SouthTilt * Mathf.Deg2Rad;
            Vector3 sunDir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * Mathf.Cos(tilt), -Mathf.Sin(angle) * Mathf.Sin(tilt)).normalized;
            // The moon rides opposite the sun, a little off so it is not exactly where the sun went down.
            Vector3 moonDir = (Quaternion.AngleAxis(18f, Vector3.up) * -sunDir + Vector3.up * 0.12f).normalized;
            float height = sunDir.y;
            float storm = SkyClock.StormStrength;

            Daylight = Smooth(-0.12f, 0.18f, height);
            Golden = height > -0.25f ? 1f - Smooth(0.03f, 0.4f, Mathf.Abs(height + 0.02f)) : 0f;
            Drama = Mathf.MoveTowards(Drama, IsFinalTrial() ? Golden : 0f, Time.deltaTime * 0.25f);

            // The light: the sun by day, the moon by night.
            bool sunUp = height >= -0.02f;
            Vector3 lightFrom = sunUp ? sunDir : moonDir;
            lightFrom.y = Mathf.Max(lightFrom.y, 0.06f);
            LightFrom = lightFrom.normalized;
            _sun.transform.rotation = Quaternion.LookRotation(-LightFrom, Vector3.up);
            float intensity = sunUp ? SunNoon * Mathf.Lerp(0.55f, 1f, Smooth(0.02f, 0.3f, height)) * Smooth(-0.02f, 0.06f, height)
                                    : MoonLight * Smooth(0.02f, 0.2f, -height);
            Color sunColor = Color.Lerp(SunWhite, SunGolden, Golden);
            sunColor = Color.Lerp(sunColor, SunSet, Golden * Smooth(0.12f, 0f, height) * 0.8f);
            Color color = sunUp ? sunColor : MoonColor;

            UpdateLightning(storm);
            intensity *= 1f - 0.55f * storm;
            intensity += _flash * 2.2f;
            color = Color.Lerp(color, new Color(0.85f, 0.9f, 1f), _flash);
            _sun.intensity = intensity;
            _sun.color = color;

            // Sky colours.
            Color zenith = Sample(ZenithKeys, height);
            Color horizon = Sample(HorizonKeys, height);
            Color glow = Sample(GlowKeys, height);
            zenith = Color.Lerp(zenith, StormZenith * Mathf.Lerp(0.35f, 1f, Daylight), storm);
            horizon = Color.Lerp(horizon, StormHorizon * Mathf.Lerp(0.35f, 1f, Daylight), storm);
            Zenith = zenith;
            Horizon = horizon;
            Shader.SetGlobalColor(GlobalHorizonId, horizon);
            Shader.SetGlobalColor(GlobalZenithId, zenith);

            // Ambient: the sky above, the horizon around, warm bounce from the ground. Never black.
            float boost = 1f + _flash * 1.5f;
            Color ground = Color.Lerp(Hex(0x2A2A3A), Hex(0x8A7A5A), Daylight);
            RenderSettings.ambientSkyColor = Color.Lerp(zenith, Color.white, 0.25f) * Mathf.Lerp(0.62f, 0.85f, Daylight) * boost;
            RenderSettings.ambientEquatorColor = Color.Lerp(horizon, zenith, 0.35f) * (Mathf.Lerp(0.55f, 0.75f, Daylight) + Golden * 0.12f) * boost;
            RenderSettings.ambientGroundColor = ground * Mathf.Lerp(0.5f, 0.6f, Daylight) * boost;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;

            if (_sky != null)
            {
                _cloudDrift += new Vector2(0.004f, 0.0016f) * Time.deltaTime * (1f + storm * 3f);
                _sky.SetColor(ZenithId, zenith);
                _sky.SetColor(HorizonId, horizon);
                _sky.SetColor(GroundId, Color.Lerp(horizon, zenith, 0.4f) * 0.85f);
                float glowStrength = (0.55f + 0.6f * Drama) * (1f - storm);
                _sky.SetColor(GlowId, new Color(glow.r, glow.g, glow.b, glowStrength));
                _sky.SetVector(SunDirId, sunDir);
                _sky.SetColor(SunColorId, sunColor * (1f - 0.85f * storm));
                _sky.SetFloat(SunSizeId, Mathf.Lerp(0.032f, 0.06f, Golden * (0.5f + 0.5f * Drama)));
                _sky.SetVector(MoonDirId, moonDir);
                _sky.SetColor(MoonColorId, new Color(MoonColor.r, MoonColor.g, MoonColor.b, (1f - Daylight * 0.85f) * (1f - storm * 0.9f)));
                _sky.SetFloat(StarsId, Smooth(-0.02f, -0.2f, height) * (1f - storm));
                _sky.SetFloat(CoverId, Mathf.Lerp(0.34f + 0.1f * Drama, 1f, storm));
                Color cloudLit = Sample(CloudLitKeys, height);
                Color cloudShade = Sample(CloudShadeKeys, height);
                _sky.SetColor(CloudLitId, Color.Lerp(cloudLit, Hex(0x8C939C) * Mathf.Lerp(0.35f, 1f, Daylight), storm));
                _sky.SetColor(CloudShadeId, Color.Lerp(cloudShade, Hex(0x4A5059) * Mathf.Lerp(0.35f, 1f, Daylight), storm));
                _sky.SetVector(CloudOffsetId, new Vector4(_cloudDrift.x, _cloudDrift.y, _cloudDrift.x * 1.6f, _cloudDrift.y * 1.3f));
                _sky.SetFloat(ExposureId, 1f + _flash * 0.9f);
            }

            UpdateRain(storm);
        }

        private static bool IsFinalTrial()
        {
            TrialManager trials = TrialManager.Instance;
            return trials != null && (trials.Phase == TrialPhase.Trial3 || trials.Phase == TrialPhase.Countdown3);
        }

        private void UpdateLightning(float storm)
        {
            _flash = Mathf.MoveTowards(_flash, 0f, Time.deltaTime * 6f);
            if (storm < 0.5f)
            {
                _nextFlash = Time.time + Random.Range(2f, 6f);
                return;
            }

            if (Time.time >= _nextFlash)
            {
                _flash = Random.Range(0.6f, 1f);
                _nextFlash = Time.time + Random.Range(4f, 11f);
                Camera sky = ViewCamera.Current;
                if (sky != null)
                {
                    // A glow in the clouds where the bolt struck, ahead of the view so it is seen.
                    Vector3 ahead = sky.transform.forward;
                    ahead.y = 0f;
                    Vector3 at = sky.transform.position + Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * ahead.normalized * 160f;
                    at.y = sky.transform.position.y + 90f;
                    SurvivalGame.Effects.Fx.Flash(at, new Color(0.75f, 0.85f, 1f) * 1.4f, 90f);
                }
                _thunderAt = Time.time + Random.Range(0.4f, 2.2f);
            }

            if (_thunderAt > 0f && Time.time >= _thunderAt)
            {
                _thunderAt = -1f;
                Camera view = ViewCamera.Current;
                if (view != null)
                {
                    Vector3 far = view.transform.position + Random.onUnitSphere * 200f;
                    far.y = view.transform.position.y + 120f;
                    SurvivalGame.Audio.Sfx.Play("sfx_thunder", far, 0.7f);
                }
            }
        }

        private void UpdateRain(float storm)
        {
            Camera view = ViewCamera.Current;
            if (storm <= 0.01f || view == null)
            {
                if (_rain != null && _rain.isEmitting)
                {
                    _rain.Stop();
                }

                return;
            }

            if (_rain == null)
            {
                _rain = MakeRain();
            }

            // From the intro's high camera the rain is put where it looks, near the ground, so it can be seen.
            Vector3 rainAt = ViewCamera.IsOverridden ? view.transform.position + view.transform.forward * 90f : view.transform.position;
            if (ViewCamera.IsOverridden)
            {
                rainAt.y = Mathf.Min(rainAt.y, 60f);
            }

            _rain.transform.position = rainAt + Vector3.up * 14f;
            // Splashes on the ground round the camera (a few raycasts a frame; looks only).
            int splashes = Mathf.RoundToInt(4f * storm);
            for (int i = 0; i < splashes; i++)
            {
                Vector2 disc = Random.insideUnitCircle * 14f;
                Vector3 top = view.transform.position + new Vector3(disc.x, 20f, disc.y);
                if (Physics.Raycast(top, Vector3.down, out RaycastHit ground, 60f, ~0, QueryTriggerInteraction.Ignore))
                {
                    SurvivalGame.Effects.Fx.Sparks(ground.point + Vector3.up * 0.02f, Vector3.up, 2, new Color(0.75f, 0.82f, 0.95f), 1.6f, 0.025f);
                }
            }
            ParticleSystem.EmissionModule emission = _rain.emission;
            emission.rateOverTime = 1400f * storm;
            if (!_rain.isEmitting)
            {
                _rain.Play();
            }
        }

        private ParticleSystem MakeRain()
        {
            GameObject go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ParticleSystem rain = go.AddComponent<ParticleSystem>();
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = rain.main;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 26f;
            main.startSize = 0.03f;
            main.startColor = new Color(0.75f, 0.8f, 0.9f, 0.3f);
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.ShapeModule shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(50f, 50f, 1f);
            ParticleSystemRenderer render = go.GetComponent<ParticleSystemRenderer>();
            render.renderMode = ParticleSystemRenderMode.Stretch;
            render.lengthScale = 3f;
            render.velocityScale = 0.02f;
            render.material = ParticleMaterials.Transparent();
            return rain;
        }

        // Interpolates a colour table by sun height.
        private static Color Sample(Color[] table, float height)
        {
            if (height <= Keys[0])
            {
                return table[0];
            }

            for (int i = 1; i < Keys.Length; i++)
            {
                if (height <= Keys[i])
                {
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Keys[i - 1], Keys[i], height));
                    return Color.Lerp(table[i - 1], table[i], t);
                }
            }

            return table[table.Length - 1];
        }

        public static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        private static float Smooth(float from, float to, float x)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));
        }
    }
}
