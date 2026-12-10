using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.World
{
    /// <summary>
    /// Draws the time of day and the weather from <see cref="SkyClock"/> on every computer (looks only).
    /// Moves the scene's directional light along the sun's path (east to west, high in the south) and, after
    /// sunset, along the moon's: night is moonlit blue and stays readable. Sets the ambient light, the procedural
    /// sky and, in a storm, dark clouds, fog, rain round the camera and lightning flashes with thunder.
    /// Created at startup, no scene wiring.
    /// </summary>
    public class SkyVisuals : MonoBehaviour
    {
        private static readonly int Exposure = Shader.PropertyToID("_Exposure");
        private static readonly int SkyTint = Shader.PropertyToID("_SkyTint");
        private static readonly int Thickness = Shader.PropertyToID("_AtmosphereThickness");
        private static readonly int SunSize = Shader.PropertyToID("_SunSize");

        // Tuning (looks only).
        private const float SouthTilt = 28f;
        private const float SunNoon = 1.5f;
        private const float MoonLight = 0.55f;

        private static readonly Color DaySky = new Color(0.62f, 0.68f, 0.8f);
        private static readonly Color DayEquator = new Color(0.5f, 0.5f, 0.5f);
        private static readonly Color DayGround = new Color(0.32f, 0.3f, 0.27f);
        private static readonly Color NightSky = new Color(0.24f, 0.3f, 0.48f);
        private static readonly Color NightEquator = new Color(0.17f, 0.21f, 0.33f);
        private static readonly Color NightGround = new Color(0.1f, 0.11f, 0.16f);
        private static readonly Color DuskSky = new Color(0.72f, 0.5f, 0.42f);
        private static readonly Color DuskEquator = new Color(0.62f, 0.4f, 0.3f);
        private static readonly Color SunWhite = new Color(1f, 0.96f, 0.9f);
        private static readonly Color SunLow = new Color(1f, 0.55f, 0.3f);
        private static readonly Color MoonColor = new Color(0.62f, 0.72f, 1f);
        private static readonly Color StormFog = new Color(0.3f, 0.33f, 0.38f);

        private Light _sun;
        private Material _sky;
        private Material _originalSky;
        private ParticleSystem _rain;
        private float _flash;
        private float _nextFlash;
        private float _thunderAt = -1f;
        private bool _baseFog;

        /// <summary>A lightning flash for a moment (the Zeus challenge's strikes call this too).</summary>
        public static void Flash(float strength = 1f)
        {
            if (_instance != null)
            {
                _instance._flash = Mathf.Max(_instance._flash, strength);
            }
        }

        private static SkyVisuals _instance;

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

        // The scene's own sun and sky. The sky material is copied so the asset is never changed.
        private void Grab()
        {
            _sun = RenderSettings.sun;
            if (_sun == null)
            {
                foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (light.type == LightType.Directional)
                    {
                        _sun = light;
                        break;
                    }
                }
            }

            Material current = RenderSettings.skybox;
            if (current != null && current != _sky && current.HasProperty(Exposure))
            {
                _originalSky = current;
                _sky = new Material(current) { name = current.name + " (sky clock)" };
                RenderSettings.skybox = _sky;
            }

            _baseFog = RenderSettings.fog;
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
            if (_sun == null)
            {
                Grab();
                if (_sun == null)
                {
                    return;
                }
            }

            float day = SkyClock.TimeOfDay;
            float angle = day * Mathf.PI * 2f;
            // Rises in the east (+x), highest in the south, sets in the west.
            float tilt = SouthTilt * Mathf.Deg2Rad;
            Vector3 sunDir = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * Mathf.Cos(tilt), -Mathf.Sin(angle) * Mathf.Sin(tilt)).normalized;
            float height = sunDir.y;

            float daylight = Smooth(-0.12f, 0.18f, height);
            float golden = height > -0.15f ? 1f - Smooth(0.05f, 0.42f, Mathf.Abs(height)) : 0f;
            float storm = SkyClock.StormStrength;

            // The light: the sun by day, the moon (opposite it) by night.
            bool sunUp = height >= 0f;
            Vector3 lightFrom = sunUp ? sunDir : -sunDir;
            _sun.transform.rotation = Quaternion.LookRotation(-lightFrom, Vector3.up);
            float intensity = sunUp ? SunNoon * Smooth(0f, 0.25f, height) : MoonLight * Smooth(0f, 0.2f, -height);
            Color color = sunUp ? Color.Lerp(SunWhite, SunLow, golden) : MoonColor;

            UpdateLightning(storm);
            intensity *= 1f - 0.6f * storm;
            intensity += _flash * 2.2f;
            color = Color.Lerp(color, new Color(0.85f, 0.9f, 1f), _flash);
            _sun.intensity = intensity;
            _sun.color = color;

            // Ambient: moonlit blue at night, warm at sunrise and sunset, plain by day.
            Color sky = Color.Lerp(NightSky, DaySky, daylight);
            Color equator = Color.Lerp(NightEquator, DayEquator, daylight);
            Color ground = Color.Lerp(NightGround, DayGround, daylight);
            sky = Color.Lerp(sky, DuskSky, golden * 0.6f);
            equator = Color.Lerp(equator, DuskEquator, golden * 0.6f);
            float dim = 1f - 0.35f * storm;
            float boost = 1f + _flash * 1.5f;
            RenderSettings.ambientSkyColor = sky * dim * boost;
            RenderSettings.ambientEquatorColor = equator * dim * boost;
            RenderSettings.ambientGroundColor = ground * dim * boost;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;

            if (_sky != null)
            {
                _sky.SetFloat(Exposure, Mathf.Lerp(0.3f, 1.3f, daylight) * (1f - 0.55f * storm) + _flash * 0.8f);
                if (_sky.HasProperty(SkyTint))
                {
                    _sky.SetColor(SkyTint, Color.Lerp(new Color(0.22f, 0.28f, 0.55f), new Color(0.5f, 0.5f, 0.5f), daylight));
                }

                if (_sky.HasProperty(Thickness))
                {
                    _sky.SetFloat(Thickness, Mathf.Lerp(1f, 1.5f, golden) + storm * 0.8f);
                }

                if (_sky.HasProperty(SunSize))
                {
                    // At night the disk is the moon.
                    _sky.SetFloat(SunSize, sunUp ? 0.045f : 0.03f);
                }
            }

            // Fog in a storm only, so the night stays clear.
            if (storm > 0.01f)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = StormFog * Mathf.Lerp(0.5f, 1f, daylight);
                RenderSettings.fogDensity = 0.0045f * storm;
            }
            else
            {
                RenderSettings.fog = _baseFog;
            }

            UpdateRain(storm);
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
                _thunderAt = Time.time + Random.Range(0.4f, 2.2f);
            }

            if (_thunderAt > 0f && Time.time >= _thunderAt)
            {
                _thunderAt = -1f;
                Camera view = Camera.main;
                if (view != null)
                {
                    Vector3 far = view.transform.position + Random.onUnitSphere * 200f;
                    far.y = view.transform.position.y + 120f;
                    SynthSounds.PlayAt(SynthSounds.Thunder, far, 0.55f, true);
                }
            }
        }

        private void UpdateRain(float storm)
        {
            Camera view = Camera.main;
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

            _rain.transform.position = view.transform.position + Vector3.up * 14f;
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
            render.material = RainMaterial();
            return rain;
        }

        // URP's transparent unlit particle material (the plain sprite shader draws stretched particles wrong here).
        private static Material RainMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                return new Material(Shader.Find("Sprites/Default"));
            }

            Material material = new Material(shader);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
            return material;
        }

        private static float Smooth(float from, float to, float x)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));
        }
    }
}
