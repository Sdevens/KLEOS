using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Long-lasting signal effects seen from far away (looks only, every computer): a column of thick smoke, a
    /// fountain of water, a rising mist. Gray-box placeholders made of simple shapes.
    /// </summary>
    public class SignalEffects : MonoBehaviour
    {
        private sealed class Emitter
        {
            public Vector3 Point;
            public Color Color;
            public float Until;
            public float Every;
            public float Next;
            public float Rise;
            public float Size;
            public float Life;
            public float Spread;
        }

        private sealed class Puff
        {
            public Transform Shape;
            public float Born;
            public float Life;
            public float Rise;
            public float Size;
            public Vector3 Drift;
        }

        private static SignalEffects _instance;
        private readonly List<Emitter> _emitters = new List<Emitter>();
        private readonly List<Puff> _puffs = new List<Puff>();

        private static SignalEffects Get()
        {
            if (_instance == null)
            {
                GameObject go = new GameObject("Signal Effects");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<SignalEffects>();
            }

            return _instance;
        }

        /// <summary>A thick column of smoke rising from a point.</summary>
        public static void Smoke(Vector3 point, Color color, float seconds)
        {
            Get()._emitters.Add(new Emitter
            {
                Point = point, Color = color, Until = Time.time + seconds, Every = 0.18f, Rise = 5f, Size = 3.2f,
                Life = 9f, Spread = 1.2f,
            });
        }

        /// <summary>A jet of water (or mist) shooting up from a point.</summary>
        public static void Jet(Vector3 point, Color color, float seconds, float rise = 14f, float size = 1.1f)
        {
            Get()._emitters.Add(new Emitter
            {
                Point = point, Color = color, Until = Time.time + seconds, Every = 0.05f, Rise = rise, Size = size,
                Life = 1.6f, Spread = 0.6f,
            });
        }

        /// <summary>Low drifting mist (a ghostly wail).</summary>
        public static void Mist(Vector3 point, Color color, float seconds)
        {
            Get()._emitters.Add(new Emitter
            {
                Point = point, Color = color, Until = Time.time + seconds, Every = 0.12f, Rise = 1.2f, Size = 2.4f,
                Life = 5f, Spread = 4f,
            });
        }

        /// <summary>Removes every effect (a new round).</summary>
        public static void ClearAll()
        {
            if (_instance == null)
            {
                return;
            }

            _instance._emitters.Clear();
            foreach (Puff puff in _instance._puffs)
            {
                if (puff.Shape != null)
                {
                    Destroy(puff.Shape.gameObject);
                }
            }

            _instance._puffs.Clear();
        }

        private void Update()
        {
            for (int i = _emitters.Count - 1; i >= 0; i--)
            {
                Emitter emitter = _emitters[i];
                if (Time.time >= emitter.Until)
                {
                    _emitters.RemoveAt(i);
                    continue;
                }

                while (Time.time >= emitter.Next)
                {
                    emitter.Next = Mathf.Max(emitter.Next + emitter.Every, Time.time - 1f);
                    Spawn(emitter);
                }
            }

            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                Puff puff = _puffs[i];
                float t = (Time.time - puff.Born) / puff.Life;
                if (puff.Shape == null || t >= 1f)
                {
                    if (puff.Shape != null)
                    {
                        Destroy(puff.Shape.gameObject);
                    }

                    _puffs.RemoveAt(i);
                    continue;
                }

                puff.Shape.position += (Vector3.up * puff.Rise * (1f - t * 0.5f) + puff.Drift) * Time.deltaTime;
                puff.Shape.localScale = Vector3.one * (puff.Size * (0.5f + t * 1.4f) * Mathf.Min(1f, (1f - t) * 4f));
            }
        }

        private void Spawn(Emitter emitter)
        {
            GameObject shape = SurvivalGame.World.Primitives.Create(PrimitiveType.Sphere);
            Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(transform, false);
            shape.transform.position = emitter.Point + Random.insideUnitSphere * emitter.Spread;
            Renderer renderer = shape.GetComponent<Renderer>();
            renderer.sharedMaterial = ChallengeKit.ClearMaterial(emitter.Color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _puffs.Add(new Puff
            {
                Shape = shape.transform, Born = Time.time, Life = emitter.Life * Random.Range(0.8f, 1.2f),
                Rise = emitter.Rise * Random.Range(0.8f, 1.2f), Size = emitter.Size,
                Drift = new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f)) + new Vector3(0.8f, 0f, 0.3f),
            });
            // Glowing motes in the signal's colour make it read as divine, not as an ordinary fire or spring.
            SurvivalGame.Effects.Fx.Motes(emitter.Point, 2, emitter.Color, emitter.Spread + 0.4f, emitter.Rise * 0.5f, 1.6f);
        }
    }
}
