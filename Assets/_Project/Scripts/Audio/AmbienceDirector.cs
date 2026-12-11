using System.Collections.Generic;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// The world's background sound on this computer (on the Game Audio object): a set of looping layers on the
    /// Ambience bus, each faded towards a weight worked out from where the camera is (Outskirts, City, Colosseum,
    /// Tunnel), the time of day, the storm and how close the sea is. Outskirts by day: wind, birds and cicadas; by
    /// night: crickets; the coast adds the sea; a storm brings rain; the tunnels shut everything else out.
    /// </summary>
    public class AmbienceDirector : MonoBehaviour
    {
        [SerializeField] private float _fadePerSecond = 0.35f;
        [SerializeField] private float _level = 0.6f;

        private readonly Dictionary<string, AudioSource> _sources = new Dictionary<string, AudioSource>();
        private readonly Dictionary<string, float> _weights = new Dictionary<string, float>();
        private Transform _listener;

        /// <summary>The weight each layer is heading for now (for the QA suite and the dev panel).</summary>
        public static IReadOnlyDictionary<string, float> Weights => _instance != null ? _instance._weights : null;

        private static AmbienceDirector _instance;

        private void Awake()
        {
            _instance = this;
            foreach (string id in AmbienceSynth.Loops)
            {
                GameObject go = new GameObject(id);
                go.transform.SetParent(transform, false);
                AudioSource source = go.AddComponent<AudioSource>();
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = 0f;
                source.outputAudioMixerGroup = GameAudio.Group(SoundBus.Ambience);
                _sources[id] = source;
                _weights[id] = 0f;
            }

            LoopLibrary.Warm(AmbienceSynth.Loops, AmbienceSynth.Render);
        }

        private void Update()
        {
            if (_listener == null)
            {
                Camera main = Camera.main;
                _listener = main != null ? main.transform : null;
            }

            Decide();
            float gain = _level * GameAudio.SourceGain(SoundBus.Ambience);
            foreach (KeyValuePair<string, AudioSource> pair in _sources)
            {
                AudioSource source = pair.Value;
                float target = _weights[pair.Key] * gain;
                source.volume = Mathf.MoveTowards(source.volume, target, _fadePerSecond * Time.unscaledDeltaTime);
                if (source.volume > 0.001f && !source.isPlaying)
                {
                    AudioClip clip = LoopLibrary.Get(pair.Key, AmbienceSynth.Render);
                    if (clip != null)
                    {
                        source.clip = clip;
                        source.time = Random.Range(0f, clip.length * 0.9f);
                        source.Play();
                    }
                }
                else if (source.volume <= 0.001f && source.isPlaying)
                {
                    source.Stop();
                }
                else if (target > 0f && source.clip == null)
                {
                    // Not ready yet: let the volume rise once the clip exists.
                    source.volume = 0f;
                    AudioClip clip = LoopLibrary.Get(pair.Key, AmbienceSynth.Render);
                    if (clip != null)
                    {
                        source.clip = clip;
                    }
                }
            }
        }

        private void Decide()
        {
            foreach (string id in AmbienceSynth.Loops)
            {
                _weights[id] = 0f;
            }

            float day = SkyVisuals.Daylight;
            float night = 1f - day;
            float storm = SkyClock.StormStrength;
            float calm = 1f - storm;
            Vector3 at = _listener != null ? _listener.position : Vector3.zero;
            float fromMiddle = new Vector2(at.x, at.z).magnitude;
            switch (AtmosphereDirector.Area)
            {
                case AtmosphereArea.Tunnel:
                    _weights["amb_tunnel"] = 0.9f;
                    return;
                case AtmosphereArea.Colosseum:
                    _weights["amb_colosseum"] = 0.8f;
                    _weights["amb_wind"] = 0.15f + storm * 0.3f;
                    _weights["amb_crickets"] = night * 0.2f * calm;
                    break;
                case AtmosphereArea.City:
                    _weights["amb_city"] = 0.7f;
                    _weights["amb_wind"] = 0.25f + storm * 0.4f;
                    _weights["amb_birds"] = day * 0.25f * calm;
                    _weights["amb_crickets"] = night * 0.35f * calm;
                    break;
                default:
                    float sea = Mathf.Clamp01((fromMiddle - 470f) / 110f);
                    float high = Mathf.Clamp01((at.y - 25f) / 40f);
                    _weights["amb_wind"] = 0.4f + high * 0.3f + storm * 0.45f;
                    _weights["amb_birds"] = day * 0.75f * calm * (1f - sea * 0.4f);
                    _weights["amb_cicadas"] = Mathf.Clamp01((day - 0.6f) * 2.5f) * 0.3f * calm * (1f - high * 0.6f);
                    _weights["amb_crickets"] = night * 0.75f * calm;
                    _weights["amb_sea"] = sea * 0.95f;
                    break;
            }

            _weights["amb_rain"] = Mathf.Clamp01(storm * 1.3f - 0.1f) * 0.85f;
        }
    }
}
