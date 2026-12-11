using System.Collections.Generic;
using SurvivalGame.Placeholders;
using UnityEngine;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// Plays sound events by id (looks and sounds only, on each computer: call it where the event is seen, not only
    /// on the host). <c>Sfx.Play("sfx_hit_flesh", position)</c> plays in the world, <c>Sfx.Play2D("sfx_ui_click")</c>
    /// on the listener. Ids, buses and loudness are in <see cref="SoundBank"/>; the clip is a final file from the
    /// registry if one was dropped in, else a CC0 stand-in from Resources/Audio/StandIn/&lt;id&gt;, else a synthesized
    /// one. A folder of files plays a random one each time.
    /// </summary>
    public static class Sfx
    {
        private const string StandInRoot = "Audio/StandIn/";
        private static readonly Dictionary<string, AudioClip[]> Clips = new Dictionary<string, AudioClip[]>();
        private static readonly Dictionary<string, float> LastPlayed = new Dictionary<string, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Clips.Clear();
            LastPlayed.Clear();
        }

        /// <summary>Every clip that can play for an id (final, stand-in files or synth), cached.</summary>
        public static AudioClip[] ClipsFor(string id)
        {
            if (Clips.TryGetValue(id, out AudioClip[] clips))
            {
                return clips;
            }

            clips = Replaceable.Clips(id);
            if (clips == null || clips.Length == 0)
            {
                clips = Resources.LoadAll<AudioClip>(StandInRoot + id);
            }

            if (clips == null || clips.Length == 0)
            {
                SoundBank.Def def = SoundBank.Get(id);
                AudioClip synth = def != null && def.Synth != null ? def.Synth() : null;
                clips = synth != null ? new[] { synth } : new AudioClip[0];
            }

            Clips[id] = clips;
            return clips;
        }

        public static AudioClip ClipFor(string id)
        {
            AudioClip[] clips = ClipsFor(id);
            return clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];
        }

        /// <summary>Plays a sound event at a point in the world (<paramref name="range"/> overrides how far it carries).</summary>
        public static AudioSource Play(string id, Vector3 position, float volume = 1f, float pitch = 1f, float range = -1f)
        {
            return PlayInternal(id, position, false, volume, pitch, range);
        }

        /// <summary>
        /// Plays the event if the bank has any sound for it and says so (true even when it was too far to be heard),
        /// so a caller with its own fallback clip only uses it when the bank has nothing.
        /// </summary>
        public static bool TryPlay(string id, Vector3 position, float volume = 1f, float pitch = 1f)
        {
            if (ClipsFor(id).Length == 0)
            {
                return false;
            }

            Play(id, position, volume, pitch);
            return true;
        }

        /// <summary>Plays a sound event on the listener (interface, announcements, your own feedback).</summary>
        public static AudioSource Play2D(string id, float volume = 1f, float pitch = 1f)
        {
            return PlayInternal(id, Vector3.zero, true, volume, pitch, -1f);
        }

        private static AudioSource PlayInternal(string id, Vector3 position, bool flat, float volume, float pitch, float range)
        {
            if (string.IsNullOrEmpty(id) || Application.isBatchMode)
            {
                return null;
            }

            SoundBank.Def def = SoundBank.Get(id);
            if (def == null)
            {
                Debug.LogWarning("[Audio] Unknown sound id " + id);
                return null;
            }

            // The same sound twice in the same instant (a sweep hitting three Spartoi) plays once.
            float now = Time.unscaledTime;
            if (LastPlayed.TryGetValue(id, out float last) && now - last < 0.035f)
            {
                return null;
            }

            LastPlayed[id] = now;
            AudioClip clip = ClipFor(id);
            SfxPool pool = SfxPool.Instance;
            if (clip == null || pool == null)
            {
                return null;
            }

            float reach = range > 0f ? range : def.Range;
            bool is2D = flat || reach <= 0f;
            float pitchVariety = def.PitchVariety;
            return pool.Play(clip, def.Bus, position, is2D, reach,
                def.Volume * volume * GameAudio.SourceGain(def.Bus),
                pitch * (1f + Random.Range(-pitchVariety, pitchVariety)));
        }
    }
}
