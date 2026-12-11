using System.Collections.Generic;
using SurvivalGame.Match;
using SurvivalGame.Menus;
using SurvivalGame.Trials;
using SurvivalGame.UI;
using UnityEngine;

namespace SurvivalGame.Fates
{
    /// <summary>
    /// The Fates' voice on this computer (every computer has one, made by <see cref="FatesBootstrap"/>). Lines are
    /// queued and played one at a time, never overlapping:
    ///   - the highest priority waiting goes first (critical > dramatic > flavor), the oldest among equals;
    ///   - a non-critical line starts at most once every <see cref="NonCriticalGap"/> seconds (forced lines, like the
    ///     first death and the last three, skip that wait but still never overlap);
    ///   - a line that waited too long is dropped (old news is worse than silence).
    /// Playing a line shows its subtitle, plays its recording (or a soft placeholder cue), lowers every other sound
    /// while it speaks, writes it to the journal, and puts its goal (if it tells players what to do) in the goals panel.
    /// </summary>
    public class FatesVoice : MonoBehaviour
    {
        /// <summary>At most one non-critical line starts in this many seconds.</summary>
        public const float NonCriticalGap = 10f;

        /// <summary>Other sounds drop to this share of their volume while a Fate speaks.</summary>
        public const float DuckLevel = 0.4f;

        /// <summary>Silence kept between two lines, in seconds.</summary>
        public const float LineGap = 0.4f;

        /// <summary>The goals-panel key used by lines that tell players what to do.</summary>
        public const string GoalKey = "fates.goal";

        private class Request
        {
            public FateLine Line;
            public bool Force;
            public float Queued;
        }

        private static readonly List<Request> Queue = new List<Request>();
        private static FatesVoice _instance;

        private readonly AudioSource[] _sources = new AudioSource[3];
        private AudioSource _snipSource;
        private float _speechEnd;
        private float _busyUntil;
        private float _lastNonCritical = -999f;
        private float _duck = 1f;
        private TrialPhase _goalPhase;
        private bool _goalSet;

        /// <summary>The line being shown now, or null.</summary>
        public static FateLine Current { get; private set; }

        /// <summary>Unscaled time until which the current subtitle stays up.</summary>
        public static float CurrentUntil { get; private set; }

        /// <summary>Unscaled time the current line started.</summary>
        public static float CurrentStarted { get; private set; }

        /// <summary>True while a recorded voice or the placeholder cue is playing.</summary>
        public static bool Speaking => _instance != null && Time.unscaledTime < _instance._speechEnd;

        /// <summary>How many lines are waiting (developer panel).</summary>
        public static int Waiting => Queue.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Queue.Clear();
            _instance = null;
            Current = null;
            CurrentUntil = 0f;
        }

        /// <summary>Queues a line to be spoken on this computer. Forced lines skip the non-critical spacing.</summary>
        public static void Say(FateLine line, bool force = false)
        {
            if (line == null || Muted)
            {
                return;
            }

            // The same event waiting twice says nothing new.
            foreach (Request waiting in Queue)
            {
                if (waiting.Line.Event == line.Event)
                {
                    return;
                }
            }

            Queue.Add(new Request { Line = line, Force = force, Queued = Time.unscaledTime });
        }

        /// <summary>Picks the next variant of an event and queues it (lines this computer decides on its own).</summary>
        public static void SayEvent(string evt, bool force = false)
        {
            Say(FatesScript.Pick(evt), force);
        }

        /// <summary>Developer panel: plays a line at once, cutting off whatever is playing and skipping every rule.</summary>
        public static void PlayNow(FateLine line)
        {
            if (_instance != null && line != null)
            {
                _instance.StopAll();
                _instance.Begin(line, false);
            }
        }

        /// <summary>The soft scissor snip played for every death.</summary>
        public static void Snip()
        {
            if (_instance != null && !Muted)
            {
                _instance._snipSource.volume = Volume * 0.55f;
                _instance._snipSource.PlayOneShot(FatesAudio.Snip);
            }
        }

        /// <summary>Forgets every waiting line and stops the voice (leaving a match).</summary>
        public static void Clear()
        {
            Queue.Clear();
            if (_instance != null)
            {
                _instance.StopAll();
            }
        }

        // Bot-only test batches run at many times normal speed: the Fates keep quiet.
        private static bool Muted => SurvivalGame.Stats.BatchRunner.Instance != null && SurvivalGame.Stats.BatchRunner.Instance.IsRunning;

        private static float Volume => Mathf.Clamp01(GameSettings.Master) * Mathf.Clamp01(GameSettings.Voice);

        private void Awake()
        {
            _instance = this;
            for (int i = 0; i < _sources.Length; i++)
            {
                _sources[i] = MakeSource("Voice " + i);
            }

            _snipSource = MakeSource("Snip");
        }

        private AudioSource MakeSource(string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.priority = 0;

            // The narration sets its own volume, so ducking the rest of the game does not duck it too.
            source.ignoreListenerVolume = true;
            source.ignoreListenerPause = true;
            return source;
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
                AudioListener.volume = Mathf.Clamp01(GameSettings.Master);
            }
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            DropStale(now);
            if (now >= _busyUntil && Queue.Count > 0)
            {
                TryStart(now);
            }

            if (Current != null && now >= CurrentUntil)
            {
                Current = null;
            }

            // Everything else in the game is lowered while a Fate speaks.
            _duck = Mathf.MoveTowards(_duck, Speaking ? DuckLevel : 1f, Time.unscaledDeltaTime * (Speaking ? 4f : 1.5f));
            AudioListener.volume = Mathf.Clamp01(GameSettings.Master) * _duck;
            float volume = Volume;
            foreach (AudioSource source in _sources)
            {
                source.volume = volume;
            }

            UpdateGoal();
        }

        private static void DropStale(float now)
        {
            for (int i = Queue.Count - 1; i >= 0; i--)
            {
                Request r = Queue[i];
                float patience = r.Line.Priority == FatePriority.Critical ? 15f : r.Force ? 14f : r.Line.Priority == FatePriority.Dramatic ? 8f : 12f;
                if (now - r.Queued > patience)
                {
                    Queue.RemoveAt(i);
                }
            }

            // Flavor never piles up.
            int flavor = 0;
            for (int i = Queue.Count - 1; i >= 0; i--)
            {
                if (Queue[i].Line.Priority == FatePriority.Flavor && !Queue[i].Force && ++flavor > 2)
                {
                    Queue.RemoveAt(i);
                }
            }
        }

        private void TryStart(float now)
        {
            Request best = null;
            foreach (Request r in Queue)
            {
                bool critical = r.Line.Priority == FatePriority.Critical;
                if (!critical && !r.Force && now < _lastNonCritical + NonCriticalGap)
                {
                    continue;
                }

                if (best == null || Rank(r) > Rank(best) || Rank(r) == Rank(best) && r.Queued < best.Queued)
                {
                    best = r;
                }
            }

            if (best == null)
            {
                return;
            }

            Queue.Remove(best);
            Begin(best.Line, true);
        }

        // Critical first, then forced dramatic lines (deaths that must be voiced), then dramatic, then flavor.
        private static int Rank(Request r)
        {
            return (int)r.Line.Priority * 2 + (r.Force ? 1 : 0);
        }

        // `withGoal` is off for the developer panel, so trying a line does not leave a stray goal behind.
        private void Begin(FateLine line, bool withGoal)
        {
            float now = Time.unscaledTime;
            float length = 0f;
            List<AudioClip> clips = FatesAudio.Clips(line);
            if (clips.Count > 0)
            {
                for (int i = 0; i < clips.Count && i < _sources.Length; i++)
                {
                    float offset = clips.Count > 1 ? FatesAudio.ChorusOffsets[i] : 0f;
                    _sources[i].clip = clips[i];
                    _sources[i].PlayDelayed(offset);
                    length = Mathf.Max(length, offset + clips[i].length);
                }
            }
            else
            {
                AudioClip cue = FatesAudio.Placeholder(line.Speaker);
                _sources[0].clip = cue;
                _sources[0].Play();
                length = cue.length;
            }

            float reading = Mathf.Max(1.8f, 1f + line.Text.Length / 17f);
            _speechEnd = now + length;
            CurrentStarted = now;
            CurrentUntil = now + Mathf.Max(length, reading) + 0.3f;
            Current = line;
            _busyUntil = CurrentUntil + LineGap;
            if (line.Priority != FatePriority.Critical)
            {
                _lastNonCritical = now;
            }

            HudJournal.Record($"{line.SpeakerName}: \"{line.Text}\"", ToneOf(line.Speaker));
            if (line.HasGoal && withGoal)
            {
                HudJournal.SetObjective(GoalKey, line.GoalTitle, line.GoalDetail, line.Priority == FatePriority.Critical ? HudTone.Danger : HudTone.Gold);
                _goalSet = true;
                _goalPhase = TrialManager.Instance != null ? TrialManager.Instance.Phase : TrialPhase.Inactive;
            }

            if (withGoal && line.Event.StartsWith("hint_", System.StringComparison.Ordinal) && SurvivalGame.Magic.ChallengeManager.Instance != null)
            {
                SurvivalGame.Magic.ChallengeManager.Instance.LocalHintGoal(line.Event.Substring(5), line.Text);
            }
        }

        // A goal from a line lasts until the step of the match it was given in is over.
        private void UpdateGoal()
        {
            if (!_goalSet)
            {
                return;
            }

            TrialManager trials = TrialManager.Instance;
            MatchManager match = MatchManager.Instance;
            bool over = trials == null || trials.Phase != _goalPhase || match == null || match.State != MatchState.Playing;
            if (over)
            {
                _goalSet = false;
                if (HudJournal.Has(GoalKey))
                {
                    HudJournal.Complete(GoalKey);
                }
            }
        }

        private void StopAll()
        {
            foreach (AudioSource source in _sources)
            {
                source.Stop();
            }

            Current = null;
            _speechEnd = 0f;
            _busyUntil = 0f;
        }

        private static HudTone ToneOf(FateSpeaker speaker)
        {
            switch (speaker)
            {
                case FateSpeaker.Atropos:
                    return HudTone.Danger;
                case FateSpeaker.Clotho:
                    return HudTone.Calm;
                default:
                    return HudTone.Gold;
            }
        }
    }
}
