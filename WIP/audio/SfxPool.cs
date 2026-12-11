using UnityEngine;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// A fixed set of audio sources reused by <see cref="Sfx"/> (no objects made per sound). When all are busy the
    /// one closest to finishing is taken. Lives on the Game Audio object.
    /// </summary>
    public class SfxPool : MonoBehaviour
    {
        [SerializeField] private int _voices = 40;

        private AudioSource[] _sources;

        public static SfxPool Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            _sources = new AudioSource[_voices];
            for (int i = 0; i < _voices; i++)
            {
                GameObject go = new GameObject("Voice " + i);
                go.transform.SetParent(transform, false);
                AudioSource source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.dopplerLevel = 0f;
                _sources[i] = source;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public AudioSource Play(AudioClip clip, SoundBus bus, Vector3 position, bool flat, float range, float volume, float pitch)
        {
            AudioSource source = Pick();
            source.transform.position = position;
            source.clip = clip;
            source.outputAudioMixerGroup = GameAudio.Group(bus);
            source.volume = Mathf.Clamp01(volume);
            source.pitch = pitch;
            source.loop = false;
            source.spatialBlend = flat ? 0f : 1f;
            if (!flat)
            {
                // Far signals (range over 300 m) stay partly heard everywhere.
                source.spatialBlend = range > 300f ? 0.6f : 1f;
                source.rolloffMode = AudioRolloffMode.Custom;
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Falloff);
                source.minDistance = 1f;
                source.maxDistance = range;
            }

            source.Play();
            return source;
        }

        // Full volume to 10% of the range, then a soft curve to silence at the range.
        private static readonly AnimationCurve Falloff = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.1f, 1f), new Keyframe(0.35f, 0.45f), new Keyframe(0.7f, 0.12f), new Keyframe(1f, 0f));

        private AudioSource Pick()
        {
            AudioSource best = _sources[0];
            float bestLeft = float.MaxValue;
            foreach (AudioSource source in _sources)
            {
                if (!source.isPlaying)
                {
                    return source;
                }

                float left = source.clip != null ? (source.clip.length - source.time) / Mathf.Max(0.01f, Mathf.Abs(source.pitch)) : 0f;
                if (left < bestLeft)
                {
                    bestLeft = left;
                    best = source;
                }
            }

            best.Stop();
            return best;
        }
    }
}
