using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// A glowing green stone a satyr guards. It pulses so it can be spotted, and touching it
    /// grants +1 Favor once per match (PlayerMagic does the touching). It stays after its satyr has gone.
    /// </summary>
    public class MagicSource : MonoBehaviour
    {
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Renderer _stone;
        [SerializeField] private Light _light;
        [SerializeField] private Color _glow = new Color(0.2f, 1f, 0.35f);
        [SerializeField, Min(0f)] private float _glowStrength = 2.5f;
        [SerializeField, Min(0f)] private float _pulseSpeed = 2f;
        [SerializeField, Range(0f, 1f)] private float _pulseDepth = 0.3f;

        private static readonly List<MagicSource> ActiveSources = new List<MagicSource>();

        /// <summary>Every source in the world. Touching one gives a player +1 Favor, once per match.</summary>
        public static IReadOnlyList<MagicSource> All => ActiveSources;

        private MaterialPropertyBlock _properties;

        private void OnEnable()
        {
            ActiveSources.Add(this);
        }

        private void OnDisable()
        {
            ActiveSources.Remove(this);
        }
        private float _phase;

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            _phase = Random.value * 10f;
        }

        private void Update()
        {
            float pulse = 1f - _pulseDepth * (0.5f + 0.5f * Mathf.Sin(Time.time * _pulseSpeed + _phase));
            _stone.GetPropertyBlock(_properties);
            _properties.SetColor(EmissionColor, _glow * (_glowStrength * pulse));
            _stone.SetPropertyBlock(_properties);
            _light.intensity = 2f * pulse;
        }
    }
}
