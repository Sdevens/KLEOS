using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.World
{
    /// <summary>
    /// Braziers and torches lit at dusk (looks only, every computer). <see cref="ArchitectureDresser"/> places the
    /// bronze and iron in its merged meshes and registers each fire point here. From dusk to dawn (and in a storm) the
    /// coals glow, fires near the camera get a flame, and the nearest few get a real flickering point light (at most
    /// <see cref="_maxLights"/>, so Forward+ stays cheap however many fires there are).
    /// </summary>
    public class NightFires : MonoBehaviour
    {
        private sealed class Fire
        {
            public Vector3 Point;
            public float Size;
            public ulong Scene;
            public Transform Root;
            public ParticleSystem Flame;
            public float Seed;
        }

        [SerializeField] private int _maxLights = 8;
        [SerializeField] private float _lightRange = 13f;
        [SerializeField] private float _lightIntensity = 2.6f;
        [SerializeField] private float _lightDistance = 75f;
        [SerializeField] private float _flameDistance = 120f;
        [SerializeField] private Color _fireColor = new Color(1f, 0.58f, 0.24f);

        private static NightFires _instance;
        private static readonly List<Fire> Fires = new List<Fire>();

        private readonly List<Light> _lights = new List<Light>();
        private readonly List<Fire> _lit = new List<Fire>();
        private Material _flameMaterial;
        private Transform _camera;
        private float _nextSort;
        private float _glow;

        /// <summary>How lit the fires are now (0 by day, 1 at night).</summary>
        public static float Lit { get; private set; }

        public static int Count => Fires.Count;

        public static int LightsOn { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            Fires.Clear();
            Lit = 0f;
            LightsOn = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject go = new GameObject("Night Fires");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<NightFires>();
        }

        /// <summary>Registers a fire (its flame and light sit at <paramref name="point"/>) belonging to a scene.</summary>
        public static void Add(Scene scene, Transform root, Vector3 point, float size)
        {
            Fires.Add(new Fire { Point = point, Size = size, Scene = scene.handle.GetRawData(), Root = root, Seed = Random.value * 50f });
        }

        private void Awake()
        {
            _flameMaterial = ParticleMaterials.Additive(ParticleMaterials.SoftDot);
            for (int i = 0; i < _maxLights; i++)
            {
                GameObject go = new GameObject("Fire Light");
                go.transform.SetParent(transform, false);
                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = _lightRange;
                light.color = _fireColor;
                light.shadows = LightShadows.None;
                light.enabled = false;
                _lights.Add(light);
            }

            SceneManager.sceneUnloaded += HandleUnloaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneUnloaded -= HandleUnloaded;
        }

        private static void HandleUnloaded(Scene scene)
        {
            Fires.RemoveAll(f => f.Scene == scene.handle.GetRawData() || f.Root == null);
        }

        private void LateUpdate()
        {
            float target = Mathf.Clamp01((0.55f - SkyVisuals.Daylight) / 0.3f);
            target = Mathf.Max(target, Mathf.Clamp01(SkyClock.StormStrength * 1.2f - 0.2f) * 0.8f);
            Lit = Mathf.MoveTowards(Lit, target, Time.unscaledDeltaTime * 0.5f);
            _glow = Mathf.Lerp(_glow, Lit * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 3f, 0.3f)), 0.3f);
            GlowMaterial.Apply(KitMaterials.Embers, new Color(1f, 0.38f, 0.1f) * (_glow * 1.5f));

            if (_camera == null)
            {
                Camera main = Camera.main;
                _camera = main != null ? main.transform : null;
            }

            if (_camera == null)
            {
                return;
            }

            if (Time.unscaledTime >= _nextSort)
            {
                _nextSort = Time.unscaledTime + 0.3f;
                UpdateFlames();
            }

            UpdateLights();
        }

        // Flames near the camera while lit; the nearest fires (within reach of a light) remembered for the lights.
        private void UpdateFlames()
        {
            Vector3 eye = _camera.position;
            _lit.Clear();
            for (int i = Fires.Count - 1; i >= 0; i--)
            {
                Fire fire = Fires[i];
                if (fire.Root == null)
                {
                    Fires.RemoveAt(i);
                    continue;
                }

                float distance = Vector3.Distance(eye, fire.Point);
                bool burning = Lit > 0.05f && distance < _flameDistance;
                if (burning && fire.Flame == null)
                {
                    fire.Flame = MakeFlame(fire);
                }

                if (fire.Flame != null)
                {
                    if (burning && !fire.Flame.isPlaying)
                    {
                        fire.Flame.Play();
                    }
                    else if (!burning && fire.Flame.isPlaying)
                    {
                        fire.Flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }

                if (burning && distance < _lightDistance)
                {
                    _lit.Add(fire);
                }
            }

            _lit.Sort((a, b) => (a.Point - eye).sqrMagnitude.CompareTo((b.Point - eye).sqrMagnitude));
        }

        private void UpdateLights()
        {
            Vector3 eye = _camera.position;
            int on = 0;
            for (int i = 0; i < _lights.Count; i++)
            {
                Light light = _lights[i];
                if (i >= _lit.Count || _lit[i].Root == null)
                {
                    light.enabled = false;
                    continue;
                }

                Fire fire = _lit[i];
                float fade = 1f - Mathf.Clamp01((Vector3.Distance(eye, fire.Point) - _lightDistance * 0.7f) / (_lightDistance * 0.3f));
                float flicker = 0.82f + 0.18f * Mathf.PerlinNoise(Time.time * 5f, fire.Seed);
                light.transform.position = fire.Point + Vector3.up * 0.35f;
                light.range = _lightRange * fire.Size;
                light.intensity = _lightIntensity * Lit * fade * flicker * fire.Size;
                light.enabled = light.intensity > 0.02f;
                on += light.enabled ? 1 : 0;
            }

            LightsOn = on;
        }

        private ParticleSystem MakeFlame(Fire fire)
        {
            GameObject go = new GameObject("Flame");
            go.transform.SetParent(fire.Root, false);
            go.transform.position = fire.Point;
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f * fire.Size, 0.5f * fire.Size);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.35f), new Color(1f, 0.45f, 0.15f));
            main.maxParticles = 40;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 26f * fire.Size;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.16f * fire.Size;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.9f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.4f, 0.12f), 0.6f), new GradientColorKey(new Color(0.5f, 0.12f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 1.6f;
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _flameMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }
    }
}
