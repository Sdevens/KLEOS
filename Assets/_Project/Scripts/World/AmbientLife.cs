using System.Collections.Generic;
using SurvivalGame.Trials;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// Life around the camera (looks only, every computer, made at startup): butterflies and drifting pollen by day,
    /// fireflies at night, flocks of small birds circling over the land and gulls over the coast. Everything follows
    /// the camera, so the cost is the same anywhere: four particle systems and a few dozen bird quads. Nothing here
    /// hides a player (tiny, sparse, never in the tunnels) and storms send it all away.
    /// </summary>
    public class AmbientLife : MonoBehaviour
    {
        [SerializeField] private float _butterflies = 7f;
        [SerializeField] private float _fireflies = 22f;
        [SerializeField] private float _pollen = 30f;
        [SerializeField] private int _flocks = 3;
        [SerializeField] private int _birdsPerFlock = 7;
        [SerializeField] private int _gulls = 6;

        private ParticleSystem _butterflySystem;
        private ParticleSystem _fireflySystem;
        private ParticleSystem _pollenSystem;
        private readonly List<Bird> _birds = new List<Bird>();
        private Material _birdMaterial;
        private Mesh _birdMesh;
        private Transform _camera;

        private sealed class Bird
        {
            public Transform Body;
            public Vector3 Centre;
            public float Radius;
            public float Height;
            public float Angle;
            public float Speed;
            public float Flap;
            public bool Gull;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Application.isBatchMode)
            {
                return;
            }

            GameObject go = new GameObject("Ambient Life");
            DontDestroyOnLoad(go);
            go.AddComponent<AmbientLife>();
        }

        private void Awake()
        {
            _butterflySystem = MakeButterflies();
            _fireflySystem = MakeFireflies();
            _pollenSystem = MakePollen();
            _birdMesh = BirdMesh();
            _birdMaterial = StylizedShader.Make(new Color(0.22f, 0.2f, 0.2f), "Bird (runtime)");
            _birdMaterial.SetFloat("_Cull", 0f);
            for (int f = 0; f < _flocks; f++)
            {
                AddFlock(false, _birdsPerFlock);
            }

            AddFlock(true, _gulls);
        }

        private void LateUpdate()
        {
            if (_camera == null)
            {
                Camera main = Camera.main;
                if (main == null)
                {
                    return;
                }

                _camera = main.transform;
            }

            Vector3 eye = _camera.position;
            bool outdoors = AtmosphereDirector.Area != AtmosphereArea.Tunnel && eye.y > -60f;
            float storm = SkyClock.StormStrength;
            float day = Mathf.Clamp01(SkyVisuals.Daylight) * (1f - storm);
            float night = Mathf.Clamp01(1f - SkyVisuals.Daylight * 1.6f) * (1f - storm);
            bool land = AtmosphereDirector.Area == AtmosphereArea.Outskirts;

            Vector3 ground = new Vector3(eye.x, WorldLayout.GroundHeight(eye), eye.z);
            if (day < 0.15f && _butterflySystem.particleCount > 0)
            {
                _butterflySystem.Clear();
            }

            if (night < 0.15f && _fireflySystem.particleCount > 0)
            {
                _fireflySystem.Clear();
            }

            Place(_butterflySystem, ground + Vector3.up * 1.2f, outdoors && land ? _butterflies * day : 0f);
            Place(_fireflySystem, ground + Vector3.up * 1f, outdoors && land ? _fireflies * night : 0f);
            Place(_pollenSystem, eye, outdoors ? _pollen * day * (land ? 1f : 0.5f) : 0f);
            UpdateBirds(eye, outdoors, day);
        }

        private static void Place(ParticleSystem system, Vector3 at, float rate)
        {
            system.transform.position = at;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = rate;
        }

        // ---------- particles ----------

        private ParticleSystem MakeSystem(string name, Material material, float boxSize, float boxHeight)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            main.playOnAwake = true;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(boxSize, boxHeight, boxSize);
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        private ParticleSystem MakeButterflies()
        {
            ParticleSystem system = MakeSystem("Butterflies", ParticleMaterials.Transparent(ButterflyTexture()), 40f, 2f);
            ParticleSystem.MainModule main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            main.startSpeed = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.93f, 0.55f), new Color(1f, 0.98f, 0.92f));
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 1.4f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.4f;
            // Wings flap: the quad squashes across quickly.
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = true;
            AnimationCurve flap = new AnimationCurve();
            for (int i = 0; i <= 60; i++)
            {
                flap.AddKey(i / 60f, 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(i * 1.7f)));
            }

            size.x = new ParticleSystem.MinMaxCurve(1f, flap);
            size.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
            FadeInOut(system, 1f);
            return system;
        }

        private ParticleSystem MakeFireflies()
        {
            ParticleSystem system = MakeSystem("Fireflies", ParticleMaterials.Additive(ParticleMaterials.SoftDot), 45f, 2.5f);
            ParticleSystem.MainModule main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSpeed = 0.15f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
            main.startColor = new Color(0.85f, 1f, 0.45f, 1f);
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.5f;
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            Gradient blink = new Gradient();
            blink.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.2f, 0.35f),
                        new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0.1f, 0.75f), new GradientAlphaKey(0.9f, 0.88f), new GradientAlphaKey(0f, 1f) });
            color.color = blink;
            return system;
        }

        private ParticleSystem MakePollen()
        {
            ParticleSystem system = MakeSystem("Pollen and dust", ParticleMaterials.Additive(ParticleMaterials.SoftDot), 30f, 10f);
            ParticleSystem.MainModule main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = 0.1f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new Color(1f, 0.92f, 0.7f, 0.35f);
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            Vector3 wind = AtmosphereDirector.Wind;
            velocity.x = new ParticleSystem.MinMaxCurve(wind.x * 0.5f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.05f);
            velocity.z = new ParticleSystem.MinMaxCurve(wind.z * 0.5f);
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.3f;
            FadeInOut(system, 0.35f);
            return system;
        }

        private static void FadeInOut(ParticleSystem system, float peak)
        {
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, 0.15f), new GradientAlphaKey(peak, 0.85f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
        }

        // A white butterfly shape (two pairs of wings); tinted by the start colour.
        private static Texture2D ButterflyTexture()
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Butterfly", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / size - 0.5f) * 2f;
                    float v = (y + 0.5f) / size - 0.5f;
                    float upper = new Vector2((u - 0.5f) / 0.5f, (v - 0.12f) / 0.36f).sqrMagnitude;
                    float lower = new Vector2((u - 0.4f) / 0.38f, (v + 0.22f) / 0.24f).sqrMagnitude;
                    float body = u < 0.06f && Mathf.Abs(v) < 0.35f ? 1f : 0f;
                    float wing = Mathf.Clamp01((1f - Mathf.Min(upper, lower)) * 6f);
                    float edge = Mathf.Clamp01((Mathf.Min(upper, lower) - 0.55f) * 4f);
                    Color c = Color.Lerp(Color.white, new Color(0.35f, 0.3f, 0.25f), edge * 0.6f + body);
                    c.a = Mathf.Max(wing, body);
                    texture.SetPixel(x, y, c);
                }
            }

            texture.Apply();
            return texture;
        }

        // ---------- birds ----------

        private void AddFlock(bool gulls, int count)
        {
            Vector2 around = Random.insideUnitCircle.normalized * Random.Range(430f, 560f);
            Vector3 centre = new Vector3(around.x, 0f, around.y);
            Material material = _birdMaterial;
            if (gulls)
            {
                material = StylizedShader.Make(new Color(0.95f, 0.95f, 0.92f), "Gull (runtime)");
                material.SetFloat("_Cull", 0f);
            }

            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject(gulls ? "Gull" : "Bird");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = _birdMesh;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.transform.localScale = Vector3.one * (gulls ? 1.3f : 0.7f);
                _birds.Add(new Bird
                {
                    Body = go.transform,
                    Centre = centre + new Vector3(Random.Range(-12f, 12f), 0f, Random.Range(-12f, 12f)),
                    Radius = Random.Range(25f, 45f),
                    Height = Random.Range(35f, 55f),
                    Angle = Random.Range(0f, Mathf.PI * 2f) * 0.25f + i * 0.08f,
                    Speed = Random.Range(0.18f, 0.24f) * (gulls ? 0.7f : 1f),
                    Flap = Random.Range(0f, 10f),
                    Gull = gulls,
                });
            }
        }

        private void UpdateBirds(Vector3 eye, bool outdoors, float day)
        {
            bool show = outdoors && day > 0.25f;
            float t = Time.time;
            foreach (Bird bird in _birds)
            {
                bird.Body.gameObject.SetActive(show);
                if (!show)
                {
                    continue;
                }

                // A flock that drifts far from the camera comes back near it, so birds are always somewhere in view.
                Vector3 flat = bird.Centre - new Vector3(eye.x, 0f, eye.z);
                if (flat.sqrMagnitude > 260f * 260f)
                {
                    Vector2 jump = Random.insideUnitCircle.normalized * Random.Range(90f, 180f);
                    Vector3 shift = new Vector3(eye.x + jump.x, 0f, eye.z + jump.y) - bird.Centre;
                    foreach (Bird mate in _birds)
                    {
                        if (mate.Gull == bird.Gull && (mate.Centre - bird.Centre).sqrMagnitude < 40f * 40f)
                        {
                            mate.Centre += shift;
                        }
                    }
                }

                if (bird.Gull)
                {
                    // Gulls keep to the coast.
                    Vector3 c = bird.Centre;
                    float r = new Vector2(c.x, c.z).magnitude;
                    if (r < 560f && r > 1f)
                    {
                        bird.Centre = c * (580f / r);
                    }
                }

                bird.Angle += bird.Speed * Time.deltaTime;
                float wobble = Mathf.Sin(t * 0.3f + bird.Flap) * 4f;
                Vector3 offset = new Vector3(Mathf.Cos(bird.Angle), 0f, Mathf.Sin(bird.Angle)) * (bird.Radius + wobble);
                Vector3 ground = bird.Centre + offset;
                float baseHeight = Mathf.Max(WorldLayout.GroundHeight(ground), bird.Gull ? -20f : 0f);
                Vector3 position = ground + Vector3.up * (baseHeight + bird.Height + Mathf.Sin(t * 0.5f + bird.Flap) * 3f);
                Vector3 forward = new Vector3(-Mathf.Sin(bird.Angle), 0f, Mathf.Cos(bird.Angle));
                bird.Body.SetPositionAndRotation(position, Quaternion.LookRotation(forward) * Quaternion.Euler(0f, 0f, -12f));
                // Flap, then glide.
                float cycle = Mathf.Repeat(t * 0.35f + bird.Flap, 1f);
                float flap = cycle < 0.4f ? Mathf.Sin(t * (bird.Gull ? 9f : 16f) + bird.Flap) : 0.15f;
                Vector3 scale = Vector3.one * (bird.Gull ? 1.3f : 0.7f);
                scale.y *= 0.4f + 0.6f * Mathf.Abs(flap);
                bird.Body.localScale = scale;
            }
        }

        // A tiny gull-wing V: body in the middle, wings angled up.
        private static Mesh BirdMesh()
        {
            Mesh mesh = new Mesh { name = "Bird" };
            mesh.vertices = new[]
            {
                new Vector3(0f, 0f, 0.35f), new Vector3(0f, 0f, -0.3f),
                new Vector3(-0.55f, 0.18f, 0.05f), new Vector3(-1.1f, 0.05f, -0.15f),
                new Vector3(0.55f, 0.18f, 0.05f), new Vector3(1.1f, 0.05f, -0.15f),
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1, 0, 1, 4, 4, 1, 5 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
