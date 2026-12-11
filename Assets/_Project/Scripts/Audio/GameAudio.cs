using System.Collections.Generic;
using SurvivalGame.Menus;
using UnityEngine;
using UnityEngine.Audio;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// The sound system's home (every computer, made at startup, survives scene loads). Owns the mixer
    /// (<c>Resources/Audio/KleosMixer</c>, groups Music, Ambience, Effects, UI, Voice, each with an exposed
    /// "&lt;Group&gt;Volume" in dB; made by KLEOS > Audio > Build Mixer) and keeps it in step with the volume settings.
    /// Master volume stays on <c>AudioListener.volume</c> (the Fates duck it). If the mixer asset is missing, the
    /// bus volume is multiplied into each sound instead, so nothing ever goes silent.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        public const string MixerPath = "Audio/KleosMixer";

        private static GameAudio _instance;
        private static AudioMixer _mixer;
        private static readonly Dictionary<SoundBus, AudioMixerGroup> Groups = new Dictionary<SoundBus, AudioMixerGroup>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _mixer = null;
            Groups.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            Ensure();
        }

        public static GameAudio Ensure()
        {
            if (_instance == null)
            {
                GameObject go = new GameObject("Game Audio");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<GameAudio>();
            }

            return _instance;
        }

        /// <summary>True when the mixer asset is loaded (volumes go through it).</summary>
        public static bool HasMixer => _mixer != null;

        public static AudioMixerGroup Group(SoundBus bus)
        {
            Ensure();
            return Groups.TryGetValue(bus, out AudioMixerGroup group) ? group : null;
        }

        /// <summary>The bus volume (0 to 1) from the settings.</summary>
        public static float SettingVolume(SoundBus bus)
        {
            switch (bus)
            {
                case SoundBus.Music: return GameSettings.Music;
                case SoundBus.Ambience: return GameSettings.Ambience;
                case SoundBus.UI: return GameSettings.UiVolume;
                case SoundBus.Voice: return GameSettings.Voice;
                default: return GameSettings.Effects;
            }
        }

        /// <summary>What a source on this bus must multiply in itself (1 when the mixer does it).</summary>
        public static float SourceGain(SoundBus bus)
        {
            return HasMixer ? 1f : SettingVolume(bus);
        }

        private void Awake()
        {
            _mixer = Resources.Load<AudioMixer>(MixerPath);
            if (_mixer != null)
            {
                foreach (SoundBus bus in System.Enum.GetValues(typeof(SoundBus)))
                {
                    AudioMixerGroup[] found = _mixer.FindMatchingGroups(bus.ToString());
                    if (found.Length > 0)
                    {
                        Groups[bus] = found[0];
                    }
                }
            }

            GameSettings.Changed += Apply;
        }

        private void Start()
        {
            Apply();
            gameObject.AddComponent<SfxPool>();
            gameObject.AddComponent<AmbienceDirector>();
            gameObject.AddComponent<MusicDirector>();
            gameObject.AddComponent<UiSounds>();
            gameObject.AddComponent<MatchSounds>();
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= Apply;
        }

        private static void Apply()
        {
            if (_mixer == null)
            {
                return;
            }

            foreach (SoundBus bus in System.Enum.GetValues(typeof(SoundBus)))
            {
                float volume = Mathf.Clamp01(SettingVolume(bus));
                _mixer.SetFloat(bus + "Volume", volume <= 0.0001f ? -80f : Mathf.Log10(volume) * 20f);
            }
        }
    }
}
