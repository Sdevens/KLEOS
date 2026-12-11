using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Effects
{
    /// <summary>
    /// The shared one-shot effects every system uses (hits, blocks, parries, spell impacts, dust, embers, signals):
    /// a handful of world-space particle systems built once in code, and every call only emits a few particles into
    /// them, so an effect costs no objects and no allocations. Looks only, runs on every computer.
    /// Readability first (ART_DIRECTION.md): short, bright, chunky shapes; colours carry the meaning (warm white hit,
    /// cool blue block, gold parry, red-orange guard break, each god its own hue); nothing lingers over a fight.
    /// Placeholder art (registry id `vfx_impacts`): soft dots, stretched sparks and rings drawn in code.
    /// </summary>
    public static class Fx
    {
        public static readonly Color HitColor = new Color(1f, 0.93f, 0.78f);
        public static readonly Color BlockColor = new Color(0.55f, 0.8f, 1f);
        public static readonly Color ParryColor = new Color(1f, 0.83f, 0.35f);
        public static readonly Color BreakColor = new Color(1f, 0.42f, 0.16f);
        public static readonly Color DustColor = new Color(0.86f, 0.78f, 0.64f);

        private static ParticleSystem _sparks;
        private static ParticleSystem _flash;
        private static ParticleSystem _ring;
        private static ParticleSystem _puff;
        private static ParticleSystem _motes;
        private static Texture2D _ringTexture;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _sparks = _flash = _ring = _puff = _motes = null;
            _ringTexture = null;
        }

        /// <summary>Builds the systems while the game boots, so the first hit costs nothing.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Prepare()
        {
            if (!Application.isBatchMode)
            {
                Ensure();
            }
        }

        /// <summary>Total particles alive now (QA: effects play and clear).</summary>
        public static int Alive
        {
            get
            {
                if (_sparks == null)
                {
                    return 0;
                }

                return _sparks.particleCount + _flash.particleCount + _ring.particleCount + _puff.particleCount +
                       _motes.particleCount;
            }
        }

        // ---------- Building blocks ----------

        /// <summary>Hot streaks thrown out from a point, mostly along <paramref name="direction"/> (zero: all round).</summary>
        public static void Sparks(Vector3 point, Vector3 direction, int count, Color color, float speed = 6f, float size = 0.05f)
        {
            if (!Ensure())
            {
                return;
            }

            Vector3 along = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.zero;
            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = (Random.onUnitSphere + along * 1.4f).normalized;
                p.position = point;
                p.velocity = dir * (speed * Random.Range(0.55f, 1.15f)) + Vector3.up * 1.2f;
                p.startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.45f));
                p.startSize = size * Random.Range(0.7f, 1.3f);
                p.startLifetime = Random.Range(0.16f, 0.34f);
                _sparks.Emit(p, 1);
            }
        }

        /// <summary>A bright soft flash that is gone in a tenth of a second.</summary>
        public static void Flash(Vector3 point, Color color, float size)
        {
            if (!Ensure())
            {
                return;
            }

            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams
            {
                applyShapeToPosition = false,
                position = point,
                velocity = Vector3.zero,
                startColor = color,
                startSize = size,
                startLifetime = 0.13f,
            };
            _flash.Emit(p, 1);
        }

        /// <summary>A ring facing the camera that grows out and fades (block, parry, a shout).</summary>
        public static void Ring(Vector3 point, Color color, float size, float seconds = 0.28f)
        {
            if (!Ensure())
            {
                return;
            }

            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams
            {
                applyShapeToPosition = false,
                position = point,
                velocity = Vector3.zero,
                startColor = color,
                startSize = size,
                startLifetime = seconds,
            };
            _ring.Emit(p, 1);
        }

        /// <summary>Soft round puffs (dust, steam, smoke) that drift up and grow.</summary>
        public static void Puff(Vector3 point, int count, Color color, float size = 0.45f, float spread = 0.3f, float rise = 0.6f)
        {
            if (!Ensure())
            {
                return;
            }

            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = Random.insideUnitSphere * spread;
                offset.y = Mathf.Abs(offset.y) * 0.4f;
                p.position = point + offset;
                p.velocity = new Vector3(offset.x, 0f, offset.z) * 2f + Vector3.up * (rise * Random.Range(0.6f, 1.2f));
                p.startColor = color;
                p.startSize = size * Random.Range(0.75f, 1.25f);
                p.startLifetime = Random.Range(0.4f, 0.7f);
                p.rotation = Random.Range(0f, 360f);
                _puff.Emit(p, 1);
            }
        }

        /// <summary>Glowing motes that float up slowly (embers, holy light, sigil dust).</summary>
        public static void Motes(Vector3 point, int count, Color color, float radius = 0.5f, float rise = 1.2f, float life = 1.4f)
        {
            if (!Ensure())
            {
                return;
            }

            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                Vector2 disc = Random.insideUnitCircle * radius;
                p.position = point + new Vector3(disc.x, Random.Range(0f, 0.3f), disc.y);
                p.velocity = new Vector3(Random.Range(-0.2f, 0.2f), rise * Random.Range(0.6f, 1.3f), Random.Range(-0.2f, 0.2f));
                p.startColor = Color.Lerp(color, Color.white, Random.Range(0f, 0.3f));
                p.startSize = Random.Range(0.06f, 0.14f);
                p.startLifetime = life * Random.Range(0.7f, 1.2f);
                _motes.Emit(p, 1);
            }
        }

        // ---------- Combat ----------

        /// <summary>
        /// What a blade, fist or arrow meeting a body looks like. <paramref name="from"/> is roughly where the blow came
        /// from (sparks fly away from it); <paramref name="heavy"/> makes it bigger.
        /// </summary>
        public static void Impact(SurvivalGame.Combat.HitOutcome outcome, Vector3 point, Vector3 from, bool heavy)
        {
            Vector3 away = point - from;
            away.y = 0f;
            float scale = heavy ? 1.35f : 1f;
            switch (outcome)
            {
                case SurvivalGame.Combat.HitOutcome.Blocked:
                    // Cool sparks off the guard and a small ring: "stopped".
                    Sparks(point, -away, heavy ? 14 : 9, BlockColor, 5f);
                    Flash(point, BlockColor * 1.2f, 0.6f * scale);
                    Ring(point, BlockColor, 1.1f * scale, 0.22f);
                    break;
                case SurvivalGame.Combat.HitOutcome.Parried:
                    // The big gold moment: a star flash, a wide ring and a spray of gold.
                    Sparks(point, Vector3.zero, 22, ParryColor, 7f, 0.06f);
                    Flash(point, ParryColor * 1.6f, 1.5f);
                    Ring(point, ParryColor, 2.6f, 0.35f);
                    Ring(point, Color.white, 1.4f, 0.2f);
                    break;
                case SurvivalGame.Combat.HitOutcome.GuardBroken:
                    Sparks(point, away, 18, BreakColor, 7f, 0.06f);
                    Flash(point, BreakColor * 1.4f, 1.1f);
                    Ring(point, BreakColor, 2f, 0.3f);
                    break;
                case SurvivalGame.Combat.HitOutcome.Hit:
                    // A warm white pop and a little dust puff: cute, no blood.
                    Sparks(point, away, heavy ? 12 : 7, HitColor, heavy ? 6.5f : 5f);
                    Flash(point, HitColor, 0.55f * scale);
                    Puff(point, heavy ? 4 : 2, new Color(1f, 0.97f, 0.92f, 0.55f), 0.32f * scale, 0.15f, 0.4f);
                    break;
            }
        }

        // ---------- Setup ----------

        private static bool Ensure()
        {
            if (_sparks != null)
            {
                return true;
            }

            if (Application.isBatchMode)
            {
                return false;
            }

            GameObject host = new GameObject("Fx (shared effects)");
            Object.DontDestroyOnLoad(host);
            Material additive = ParticleMaterials.Additive(ParticleMaterials.SoftDot);
            Material soft = ParticleMaterials.Transparent(ParticleMaterials.SoftDot);
            Material ring = ParticleMaterials.Additive(RingTexture);

            _sparks = Make(host, "Sparks", additive, 400, 2.2f, ParticleSystemRenderMode.Stretch,
                AnimationCurve.Linear(0f, 1f, 1f, 0.2f), FadeOut(0.6f));
            ParticleSystemRenderer sparkRenderer = _sparks.GetComponent<ParticleSystemRenderer>();
            sparkRenderer.velocityScale = 0.045f;
            sparkRenderer.lengthScale = 1.2f;
            _flash = Make(host, "Flash", additive, 40, 0f, ParticleSystemRenderMode.Billboard,
                AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.1f), FadeOut(0.2f));
            _ring = Make(host, "Rings", ring, 40, 0f, ParticleSystemRenderMode.Billboard,
                AnimationCurve.EaseInOut(0f, 0.25f, 1f, 1f), FadeOut(0.35f));
            _puff = Make(host, "Puffs", soft, 200, -0.05f, ParticleSystemRenderMode.Billboard,
                AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.4f), FadeOut(0.3f));
            _motes = Make(host, "Motes", additive, 400, -0.02f, ParticleSystemRenderMode.Billboard,
                AnimationCurve.EaseInOut(0f, 1f, 1f, 0.3f), FadeInOut());
            ParticleSystem.NoiseModule noise = _motes.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.8f;
            ParticleSystem.LimitVelocityOverLifetimeModule drag = _puff.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 3f;
            return true;
        }

        private static ParticleSystem Make(GameObject host, string name, Material material, int max, float gravity,
            ParticleSystemRenderMode mode, AnimationCurve sizeCurve, Gradient fade)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(host.transform, false);
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.startRotation = 0f;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = fade;
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mode;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingFudge = -10f;
            system.Play();
            return system;
        }

        private static Gradient FadeOut(float holdUntil)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, holdUntil), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        private static Gradient FadeInOut()
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        private static Texture2D RingTexture
        {
            get
            {
                if (_ringTexture != null)
                {
                    return _ringTexture;
                }

                const int size = 64;
                _ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Fx Ring" };
                Color[] pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.82f) / 0.1f);
                        a = a * a * (3f - 2f * a);
                        pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                }

                _ringTexture.SetPixels(pixels);
                _ringTexture.Apply();
                return _ringTexture;
            }
        }
    }
}
