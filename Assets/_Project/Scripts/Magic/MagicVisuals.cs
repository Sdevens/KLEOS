using SurvivalGame.Effects;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Everything spells look like, drawn from simple shapes and lines on every computer (the host sends effect
    /// calls, nothing here changes the game). Placeholder art: swap the methods for real effects later.
    /// </summary>
    public static class MagicVisuals
    {
        private sealed class Runner : MonoBehaviour
        {
            public readonly List<Effect> Effects = new List<Effect>();

            private void Update()
            {
                for (int i = Effects.Count - 1; i >= 0; i--)
                {
                    Effect effect = Effects[i];
                    if (effect.Object == null || !effect.Tick(effect))
                    {
                        if (effect.Object != null)
                        {
                            UnityEngine.Object.Destroy(effect.Object);
                        }

                        Effects.RemoveAt(i);
                    }
                }
            }
        }

        private sealed class Effect
        {
            public GameObject Object;
            public float Born;
            public float Until;
            public Func<Effect, bool> Tick;
            public Vector3 Velocity;
            public float Size;
            public Color Color;
            public int Key;
            public Transform Follow;
            public LineRenderer Line;
            public LineRenderer Arc;
            public God God;
            public Renderer[] Parts;
        }

        private static Runner _runner;
        private static Material _material;
        private static readonly Dictionary<int, Effect> Beams = new Dictionary<int, Effect>();
        private static readonly Dictionary<int, Effect> BoltsById = new Dictionary<int, Effect>();
        private static readonly Dictionary<int, Effect> VinesById = new Dictionary<int, Effect>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _runner = null;
            _material = null;
            Beams.Clear();
            BoltsById.Clear();
            VinesById.Clear();
        }

        private static Runner GetRunner()
        {
            if (_runner == null)
            {
                GameObject host = new GameObject("Magic Visuals");
                UnityEngine.Object.DontDestroyOnLoad(host);
                _runner = host.AddComponent<Runner>();
            }

            return _runner;
        }

        private static Material Lit(Color color)
        {
            if (_material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                _material = new Material(shader);
            }

            Material copy = new Material(_material);
            copy.color = color;
            if (copy.HasProperty("_BaseColor"))
            {
                copy.SetColor("_BaseColor", color);
            }

            return copy;
        }

        private static GameObject Shape(PrimitiveType type, Color color, Vector3 position, Vector3 scale)
        {
            GameObject shape = SurvivalGame.World.Primitives.Create(type);
            UnityEngine.Object.Destroy(shape.GetComponent<Collider>());
            shape.transform.position = position;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = Lit(color);
            return shape;
        }

        private static Effect Add(GameObject go, float seconds, Func<Effect, bool> tick)
        {
            Effect effect = new Effect { Object = go, Born = Time.time, Until = Time.time + seconds, Tick = tick };
            GetRunner().Effects.Add(effect);
            return effect;
        }

        private static LineRenderer NewLine(Color color, float width)
        {
            GameObject go = new GameObject("Beam");
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.material = Lit(color);
            line.startColor = color;
            line.endColor = color;
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 4;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        // ---------- Beams ----------

        public static void Beam(ulong owner, God god, Vector3 from, Vector3 to, Vector3 arcFrom, bool hasArc)
        {
            int key = (int)owner;
            SpellBook.Spell spell = SpellBook.Get(god);
            if (!Beams.TryGetValue(key, out Effect beam) || beam.Object == null)
            {
                LineRenderer line = NewLine(spell.Color, god == God.Zeus ? 0.12f : 0.3f);
                LineRenderer arc = NewLine(spell.Color, 0.08f);
                arc.transform.SetParent(line.transform);
                beam = Add(line.gameObject, 0.3f, e =>
                {
                    return Time.time < e.Until;
                });
                beam.Line = line;
                beam.Arc = arc;
                beam.God = god;
                Beams[key] = beam;
            }

            beam.Until = Time.time + 0.3f;
            bool lightning = god == God.Zeus;
            bool drain = god == God.Hades;
            int points = lightning ? 9 : drain ? 14 : 2;
            beam.Line.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / (float)(points - 1));
                if (lightning && i > 0 && i < points - 1)
                {
                    p += UnityEngine.Random.insideUnitSphere * 0.25f;
                }
                else if (drain && i > 0 && i < points - 1)
                {
                    // A writhing ribbon of souls drawn back toward the caster.
                    float wave = Mathf.Sin(i * 1.3f - Time.time * 14f) * 0.22f;
                    p += Vector3.up * wave + Vector3.Cross(to - from, Vector3.up).normalized * (wave * 0.6f);
                }

                beam.Line.SetPosition(i, p);
            }

            if (drain)
            {
                beam.Line.startWidth = 0.28f;
                beam.Line.endWidth = 0.12f;
            }
            else if (!lightning)
            {
                // A cone of flame: thin at the hand, wide at the far end, flickering.
                float flicker = 0.85f + UnityEngine.Random.value * 0.3f;
                beam.Line.startWidth = 0.15f;
                beam.Line.endWidth = Mathf.Min(3.2f, (to - from).magnitude * 0.35f) * flicker;
            }

            // Particles on top of the shape (Effects/Fx): what each god's beam throws off.
            if (lightning)
            {
                if (UnityEngine.Random.value < 0.5f)
                {
                    Fx.Sparks(to, Vector3.zero, 3, spell.Color, 5f, 0.04f);
                    Fx.Flash(to, spell.Color * 1.3f, 0.7f);
                }
            }
            else if (drain)
            {
                // Dark motes pulled from the target toward the caster.
                Fx.Motes(Vector3.Lerp(to, from, UnityEngine.Random.value * 0.4f) + Vector3.down * 0.2f, 1, spell.Color, 0.25f, 0.4f, 0.5f);
            }
            else
            {
                // Forge fire: embers and heat flicker at the far end of the cone.
                Fx.Sparks(to + UnityEngine.Random.insideUnitSphere * 0.6f, to - from, 2, spell.Color, 3.5f, 0.06f);
                if (UnityEngine.Random.value < 0.35f)
                {
                    Fx.Puff(to, 1, new Color(0.35f, 0.3f, 0.28f, 0.35f), 0.6f, 0.5f, 1f);
                }
            }

            beam.Arc.enabled = hasArc;
            if (hasArc)
            {
                beam.Arc.positionCount = 6;
                for (int i = 0; i < 6; i++)
                {
                    Vector3 p = Vector3.Lerp(to, arcFrom, i / 5f);
                    if (i > 0 && i < 5)
                    {
                        p += UnityEngine.Random.insideUnitSphere * 0.25f;
                    }

                    beam.Arc.SetPosition(i, p);
                }
            }
        }

        public static void EndBeam(ulong owner)
        {
            int key = (int)owner;
            if (Beams.TryGetValue(key, out Effect beam))
            {
                beam.Until = 0f;
                Beams.Remove(key);
            }
        }

        // ---------- Bolts ----------

        public static void Bolt(int id, God god, Vector3 position, Vector3 velocity, float life)
        {
            Color color = SpellBook.Get(god).Color;
            GameObject orb = Shape(PrimitiveType.Sphere, color, position, Vector3.one * 0.45f);
            Effect bolt = Add(orb, life + 0.2f, e =>
            {
                e.Object.transform.position += e.Velocity * Time.deltaTime;
                float pulse = 0.4f + 0.12f * Mathf.Sin(Time.time * 30f);
                e.Object.transform.localScale = Vector3.one * pulse;
                // A short glittering tail, so a bolt can be read in flight.
                Fx.Motes(e.Object.transform.position, 1, e.Color, 0.08f, 0.1f, 0.35f);
                return Time.time < e.Until;
            });
            bolt.Velocity = velocity;
            bolt.Color = color;
            BoltsById[id] = bolt;
        }

        public static void EndBolt(int id, God god, Vector3 point)
        {
            if (BoltsById.TryGetValue(id, out Effect bolt))
            {
                bolt.Until = 0f;
                BoltsById.Remove(id);
            }

            Burst(point, SpellBook.Get(god).Color, 1.1f);
        }

        // ---------- Bursts ----------

        public static void Burst(Vector3 point, Color color, float size)
        {
            GameObject ball = Shape(PrimitiveType.Sphere, color, point, Vector3.one * 0.2f);
            Effect burst = Add(ball, 0.35f, e =>
            {
                float t = (Time.time - e.Born) / 0.35f;
                e.Object.transform.localScale = Vector3.one * (e.Size * (0.3f + t));
                return t < 1f;
            });
            burst.Size = size;
            Fx.Sparks(point, Vector3.zero, Mathf.RoundToInt(6 + size * 6f), color, 3f + size * 2.5f, 0.06f);
            Fx.Flash(point, color * 1.4f, size * 1.1f);
            Fx.Ring(point, color, size * 2f, 0.3f);
        }

        // ---------- Vines ----------

        public static void Vines(int id, Vector3 point, float radius, float seconds)
        {
            GameObject root = new GameObject("Vines");
            root.transform.position = point;
            Color green = new Color(0.25f, 0.65f, 0.2f);
            for (int i = 0; i < 9; i++)
            {
                float angle = i * 40f + UnityEngine.Random.Range(-10f, 10f);
                float distance = UnityEngine.Random.Range(0.2f, radius * 0.8f);
                Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
                float height = UnityEngine.Random.Range(1.2f, 2.2f);
                GameObject vine = Shape(PrimitiveType.Cube, green, point + offset + Vector3.up * (height * 0.5f),
                    new Vector3(0.14f, height, 0.14f));
                vine.transform.rotation = Quaternion.Euler(UnityEngine.Random.Range(-15f, 15f), angle, UnityEngine.Random.Range(-15f, 15f));
                vine.transform.SetParent(root.transform, true);
            }

            Effect effect = Add(root, seconds, e =>
            {
                // They sway and grow in over the first moments.
                float grow = Mathf.Clamp01((Time.time - e.Born) / 0.25f);
                e.Object.transform.localScale = new Vector3(1f, grow, 1f);
                return Time.time < e.Until;
            });
            VinesById[id] = effect;
            Fx.Puff(point + Vector3.up * 0.1f, 6, new Color(0.55f, 0.47f, 0.34f, 0.55f), 0.6f, radius * 0.6f, 0.5f);
            Fx.Motes(point, 10, new Color(0.5f, 0.95f, 0.4f), radius * 0.7f, 1f, 1.2f);
        }

        public static void BurnVines(int id, Vector3 point, bool burning)
        {
            if (VinesById.TryGetValue(id, out Effect vines))
            {
                vines.Until = 0f;
                if (burning && vines.Object != null)
                {
                    point = vines.Object.transform.position;
                }

                VinesById.Remove(id);
            }

            if (burning)
            {
                Burst(point + Vector3.up, SpellBook.Get(God.Hephaestus).Color, 3f);
                Fx.Motes(point, 30, new Color(1f, 0.55f, 0.2f), 1.5f, 2.2f, 1.6f);
                Fx.Puff(point + Vector3.up, 6, new Color(0.25f, 0.22f, 0.2f, 0.5f), 1.2f, 1f, 1.4f);
            }
        }

        // ---------- See-through and glassy shapes ----------

        private static Material _seeThrough;

        private static Material Glass(Color color)
        {
            Material material = new Material(Shader.Find("Sprites/Default")) { color = color };
            return material;
        }

        private static GameObject GlassShape(PrimitiveType type, Color color, Vector3 position, Vector3 scale)
        {
            GameObject shape = SurvivalGame.World.Primitives.Create(type);
            UnityEngine.Object.Destroy(shape.GetComponent<Collider>());
            shape.transform.position = position;
            shape.transform.localScale = scale;
            Renderer renderer = shape.GetComponent<Renderer>();
            renderer.sharedMaterial = Glass(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return shape;
        }

        // ---------- Artemis: the mark (caster only) ----------

        /// <summary>A silver outline round a marked target, drawn through walls, for this screen only.</summary>
        public static void Mark(Transform target, float height, float seconds)
        {
            if (target == null)
            {
                return;
            }

            if (_seeThrough == null)
            {
                Shader shader = Shader.Find("KLEOS/See Through");
                _seeThrough = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
                _seeThrough.color = new Color(0.8f, 0.9f, 1f, 0.75f);
            }

            GameObject shape = SurvivalGame.World.Primitives.Create(PrimitiveType.Capsule);
            UnityEngine.Object.Destroy(shape.GetComponent<Collider>());
            Renderer renderer = shape.GetComponent<Renderer>();
            renderer.sharedMaterial = _seeThrough;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float h = Mathf.Max(0.8f, height);
            shape.transform.localScale = new Vector3(h * 0.42f, h * 0.5f, h * 0.42f);
            Effect effect = Add(shape, seconds, e =>
            {
                if (e.Follow == null)
                {
                    return false;
                }

                e.Object.transform.position = e.Follow.position + Vector3.up * (e.Size * 0.5f);
                bool blink = e.Until - Time.time < 1.2f && Mathf.Repeat(Time.time * 4f, 1f) < 0.4f;
                e.Object.SetActive(!blink);
                return Time.time < e.Until;
            });
            effect.Follow = target;
            effect.Size = h;
        }

        // ---------- Athena: the shield ----------

        public static void Aegis(Transform holder, Color color, float seconds)
        {
            if (holder == null)
            {
                return;
            }

            Color glass = new Color(color.r, color.g, color.b, 0.35f);
            GameObject shield = GlassShape(PrimitiveType.Cylinder, glass, holder.position, new Vector3(1.9f, 0.03f, 1.9f));
            GameObject rim = GlassShape(PrimitiveType.Cylinder, new Color(color.r, color.g, color.b, 0.8f), holder.position,
                new Vector3(0.5f, 0.05f, 0.5f));
            rim.transform.SetParent(shield.transform, true);
            Effect effect = Add(shield, seconds, e =>
            {
                if (e.Follow == null)
                {
                    return false;
                }

                // Stands upright 0.8 m in front of the body, facing out.
                Transform body = e.Follow;
                e.Object.transform.position = body.position + Vector3.up * 1.1f + body.forward * 0.8f;
                e.Object.transform.rotation = Quaternion.LookRotation(body.forward) * Quaternion.Euler(90f, 0f, 0f);
                float grow = Mathf.Clamp01((Time.time - e.Born) / 0.15f);
                float fade = Mathf.Clamp01((e.Until - Time.time) / 0.3f);
                e.Object.transform.localScale = new Vector3(1.9f, 0.03f, 1.9f) * Mathf.Min(grow, fade);
                return Time.time < e.Until;
            });
            effect.Follow = holder;
        }

        /// <summary>A flash on the shield where something was stopped.</summary>
        public static void AegisBlock(Vector3 point, Color color)
        {
            Burst(point, color, 0.9f);
            Fx.Sparks(point, Vector3.zero, 10, color, 5f);
        }

        // ---------- Ares: the war cry aura ----------

        public static void Aura(Transform holder, Color color, float seconds, float shoutRadius)
        {
            if (holder == null)
            {
                return;
            }

            // The shout: a red ring that rushes out.
            GameObject ring = GlassShape(PrimitiveType.Cylinder, new Color(color.r, color.g, color.b, 0.45f),
                holder.position + Vector3.up * 0.1f, new Vector3(0.5f, 0.02f, 0.5f));
            Effect shout = Add(ring, 0.45f, e =>
            {
                float t = (Time.time - e.Born) / 0.45f;
                float size = Mathf.Lerp(0.5f, e.Size * 2f, t);
                e.Object.transform.localScale = new Vector3(size, 0.02f, size);
                return t < 1f;
            });
            shout.Size = shoutRadius;
            Fx.Ring(holder.position + Vector3.up, color, shoutRadius * 1.2f, 0.4f);
            Fx.Puff(holder.position + Vector3.up * 0.1f, 8, new Color(0.86f, 0.78f, 0.64f, 0.5f), 0.7f, 1f, 0.4f);

            // The fury: a flickering red glow round the body while it lasts.
            GameObject glow = GlassShape(PrimitiveType.Sphere, new Color(color.r, color.g, color.b, 0.22f), holder.position,
                new Vector3(1.3f, 2.1f, 1.3f));
            Effect effect = Add(glow, seconds, e =>
            {
                if (e.Follow == null)
                {
                    return false;
                }

                e.Object.transform.position = e.Follow.position + Vector3.up * 0.95f;
                float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 18f);
                if (UnityEngine.Random.value < 0.4f)
                {
                    Fx.Motes(e.Follow.position, 1, new Color(1f, 0.35f, 0.2f), 0.5f, 1.4f, 0.7f);
                }

                e.Object.transform.localScale = new Vector3(1.3f, 2.1f, 1.3f) * pulse;
                return Time.time < e.Until;
            });
            effect.Follow = holder;
        }

        // ---------- Poseidon: the wave and soaked targets ----------

        public static void Wave(Vector3 origin, Vector3 direction, float range, float arc, Color color)
        {
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.forward;
            GameObject wave = new GameObject("Tidal Wave");
            wave.transform.position = origin;
            wave.transform.rotation = Quaternion.LookRotation(direction);
            int pieces = 9;
            for (int i = 0; i < pieces; i++)
            {
                float angle = Mathf.Lerp(-arc, arc, i / (float)(pieces - 1));
                GameObject crest = GlassShape(PrimitiveType.Cube, new Color(color.r, color.g, color.b, 0.55f), origin,
                    new Vector3(1.4f, 1.6f, 0.5f));
                crest.transform.SetParent(wave.transform, false);
                crest.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
                crest.name = angle.ToString("0");
            }

            Effect effect = Add(wave, 0.7f, e =>
            {
                float t = (Time.time - e.Born) / 0.7f;
                float distance = Mathf.Lerp(1f, e.Size, t);
                float height = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 2.2f + 0.3f;
                foreach (Transform crest in e.Object.transform)
                {
                    crest.localPosition = crest.localRotation * Vector3.forward * distance + Vector3.up * (height * 0.5f);
                    crest.localScale = new Vector3(distance * 0.32f, height, 0.5f);
                    if (UnityEngine.Random.value < 0.25f)
                    {
                        // Spray off the crest.
                        Fx.Puff(crest.position + Vector3.up * (height * 0.5f), 1, new Color(0.9f, 0.97f, 1f, 0.6f), 0.5f, 0.3f, 1.2f);
                    }
                }

                return t < 1f;
            });
            effect.Size = range;
        }

        /// <summary>The puddle the wave leaves: a flat pool that spreads out, ripples, and shrinks away at the end.</summary>
        public static void Puddle(Vector3 point, float radius, float seconds, Color color)
        {
            GameObject pool = GlassShape(PrimitiveType.Cylinder, new Color(color.r, color.g, color.b, 0.5f), point + Vector3.up * 0.04f,
                new Vector3(0.1f, 0.02f, 0.1f));
            Add(pool, seconds, e =>
            {
                float grow = Mathf.Clamp01((Time.time - e.Born) / 0.6f);
                float fade = Mathf.Clamp01((e.Until - Time.time) / 1.5f);
                float size = radius * 2f * Mathf.SmoothStep(0f, 1f, grow) * Mathf.Lerp(0.6f, 1f, fade);
                e.Object.transform.localScale = new Vector3(size, 0.02f, size);
                if (UnityEngine.Random.value < 0.08f)
                {
                    Vector2 spot = UnityEngine.Random.insideUnitCircle * radius * 0.85f;
                    Fx.Puff(point + new Vector3(spot.x, 0.1f, spot.y), 1, new Color(0.85f, 0.95f, 1f, 0.45f), 0.25f, 0.2f, 0.6f);
                }

                return Time.time < e.Until;
            });
            Fx.Puff(point + Vector3.up * 0.2f, 6, new Color(0.85f, 0.95f, 1f, 0.6f), 0.7f, radius * 0.5f, 0.8f);
        }

        public static void Soak(Transform target, float seconds)
        {
            if (target == null)
            {
                return;
            }

            GameObject drops = GlassShape(PrimitiveType.Sphere, new Color(0.3f, 0.6f, 1f, 0.25f), target.position,
                new Vector3(1.1f, 1.9f, 1.1f));
            Effect effect = Add(drops, seconds, e =>
            {
                if (e.Follow == null)
                {
                    return false;
                }

                e.Object.transform.position = e.Follow.position + Vector3.up * 0.95f;
                if (UnityEngine.Random.value < 0.3f)
                {
                    Fx.Sparks(e.Follow.position + Vector3.up * 1.4f, Vector3.down, 1, new Color(0.5f, 0.75f, 1f), 1f, 0.04f);
                }

                return Time.time < e.Until;
            });
            effect.Follow = target;
        }

        // ---------- Challenges: shafts of light, the risen sigil ----------

        /// <summary>A tall shaft of light standing on a point (signals: sunbeam, moonbeam). Seen from far away.</summary>
        public static void Pillar(Vector3 point, Color color, float height, float width, float seconds)
        {
            GameObject pillar = GlassShape(PrimitiveType.Cylinder, new Color(color.r, color.g, color.b, 0.4f),
                point + Vector3.up * (height * 0.5f), new Vector3(width, height * 0.5f, width));
            GameObject core = GlassShape(PrimitiveType.Cylinder, new Color(1f, 1f, 1f, 0.55f),
                point + Vector3.up * (height * 0.5f), new Vector3(width * 0.35f, height * 0.5f, width * 0.35f));
            core.transform.SetParent(pillar.transform, true);
            Effect effect = Add(pillar, seconds, e =>
            {
                float grow = Mathf.Clamp01((Time.time - e.Born) / 0.6f);
                float fade = Mathf.Clamp01((e.Until - Time.time) / 2f);
                float width = e.Size * (1f + 0.08f * Mathf.Sin(Time.time * 5f)) * Mathf.Min(grow, fade);
                e.Object.transform.localScale = new Vector3(width, e.Object.transform.localScale.y, width);
                if (UnityEngine.Random.value < 0.5f)
                {
                    // Light motes climbing the shaft.
                    Fx.Motes(e.Velocity, 1, e.Color, e.Size * 0.4f, 3f, 2.2f);
                }

                return Time.time < e.Until;
            });
            effect.Size = width;
            effect.Velocity = point;
            effect.Color = color;
        }

        /// <summary>A beam of light between two points (Apollo's mirrors), refreshed while it lasts.</summary>
        public static void Ray(int key, Vector3 from, Vector3 to, Color color, float width)
        {
            key = 900000 + key;
            if (!Beams.TryGetValue(key, out Effect ray) || ray.Object == null)
            {
                LineRenderer line = NewLine(color, width);
                ray = Add(line.gameObject, 0.3f, e => Time.time < e.Until);
                ray.Line = line;
                Beams[key] = ray;
            }

            ray.Until = Time.time + 0.35f;
            ray.Line.positionCount = 2;
            ray.Line.SetPosition(0, from);
            ray.Line.SetPosition(1, to);
        }

        /// <summary>A sigil rising from an altar in light: the reveal when a challenge is won.</summary>
        public static void RisingSigil(Vector3 point, Color color, float seconds)
        {
            GameObject root = new GameObject("Rising Sigil");
            root.transform.position = point;
            GameObject stone = Shape(PrimitiveType.Cube, new Color(0.3f, 0.3f, 0.32f), point, new Vector3(0.34f, 0.44f, 0.07f));
            stone.transform.SetParent(root.transform, true);
            GameObject rune = Shape(PrimitiveType.Cube, color, point + Vector3.forward * 0.04f, new Vector3(0.08f, 0.32f, 0.02f));
            rune.transform.SetParent(root.transform, true);
            GameObject shaft = GlassShape(PrimitiveType.Cylinder, new Color(color.r, color.g, color.b, 0.35f), point + Vector3.up * 3f,
                new Vector3(0.9f, 3f, 0.9f));
            shaft.transform.SetParent(root.transform, true);
            Effect effect = Add(root, seconds, e =>
            {
                float t = Mathf.Clamp01((Time.time - e.Born) / e.Size);
                float rise = Mathf.SmoothStep(0f, 1.6f, t);
                Transform tr = e.Object.transform;
                tr.GetChild(0).position = e.Velocity + Vector3.up * rise;
                tr.GetChild(1).position = e.Velocity + Vector3.up * rise + tr.GetChild(0).forward * 0.04f;
                tr.GetChild(0).rotation = Quaternion.Euler(0f, Time.time * 140f, 0f);
                tr.GetChild(1).rotation = tr.GetChild(0).rotation;
                float width = 0.9f * (1f - t * 0.6f);
                tr.GetChild(2).localScale = new Vector3(width, 3f, width);
                return Time.time < e.Until;
            });
            effect.Velocity = point;
            effect.Size = seconds;
            Fx.Motes(point, 40, color, 1f, 1.6f, 2.4f);
            Fx.Ring(point + Vector3.up * 0.3f, color, 4f, 0.6f);
            for (int i = 0; i < 3; i++)
            {
                Burst(point + Vector3.up * (0.4f * i), color, 1.2f + i * 0.4f);
            }
        }

        // ---------- The Unique's storm cloud ----------

        public static void Cloud(Transform holder, float seconds)
        {
            if (holder == null)
            {
                return;
            }

            GameObject cloud = new GameObject("Storm Cloud");
            cloud.transform.position = holder.position;
            Color gray = new Color(0.32f, 0.34f, 0.42f);
            for (int i = 0; i < 5; i++)
            {
                Vector3 offset = new Vector3(UnityEngine.Random.Range(-2f, 2f), UnityEngine.Random.Range(-0.4f, 0.4f),
                    UnityEngine.Random.Range(-2f, 2f));
                GameObject puff = Shape(PrimitiveType.Sphere, gray, holder.position + Vector3.up * 14f + offset,
                    new Vector3(UnityEngine.Random.Range(3f, 5f), UnityEngine.Random.Range(1.5f, 2.5f), UnityEngine.Random.Range(3f, 5f)));
                puff.transform.SetParent(cloud.transform, true);
            }

            GameObject bolt = Shape(PrimitiveType.Cube, SpellBook.Get(God.Zeus).Color, holder.position + Vector3.up * 7f,
                new Vector3(0.18f, 14f, 0.18f));
            bolt.transform.SetParent(cloud.transform, true);

            Effect effect = Add(cloud, seconds, e =>
            {
                if (e.Follow != null)
                {
                    e.Object.transform.position = e.Follow.position;
                }

                // The bolt of lightning under the cloud flashes.
                Transform flash = e.Object.transform.GetChild(e.Object.transform.childCount - 1);
                bool lit = Mathf.Repeat(Time.time * 5f, 1f) < 0.35f;
                if (lit && !flash.gameObject.activeSelf)
                {
                    Fx.Flash(flash.position + Vector3.up * 6f, SpellBook.Get(God.Zeus).Color * 1.5f, 6f);
                }

                flash.gameObject.SetActive(lit);
                return Time.time < e.Until;
            });
            effect.Follow = holder;
        }
    }
}
