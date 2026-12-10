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
            GameObject shape = GameObject.CreatePrimitive(type);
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
            int points = lightning ? 9 : 2;
            beam.Line.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / (float)(points - 1));
                if (lightning && i > 0 && i < points - 1)
                {
                    p += UnityEngine.Random.insideUnitSphere * 0.25f;
                }

                beam.Line.SetPosition(i, p);
            }

            if (!lightning)
            {
                // A cone of flame: thin at the hand, wide at the far end, flickering.
                float flicker = 0.85f + UnityEngine.Random.value * 0.3f;
                beam.Line.startWidth = 0.15f;
                beam.Line.endWidth = Mathf.Min(3.2f, (to - from).magnitude * 0.35f) * flicker;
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
                return Time.time < e.Until;
            });
            bolt.Velocity = velocity;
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
                flash.gameObject.SetActive(Mathf.Repeat(Time.time * 5f, 1f) < 0.35f);
                return Time.time < e.Until;
            });
            effect.Follow = holder;
        }
    }
}
