using SurvivalGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Trials
{
    /// <summary>
    /// Turns the trial's events into words on the screen through the shared message system
    /// (<see cref="HudMessages"/>): an announcement when a phase begins and the big countdown before a trial. The
    /// clock, step and objective live in the status panel (<see cref="HudStatusPanel"/>). It also draws the black dip
    /// used by looping tunnels. Builds its own canvas, so nothing needs wiring in a scene.
    /// </summary>
    public class TrialHud : MonoBehaviour
    {
        private const string CountdownKey = "trial.countdown";

        [SerializeField, Min(0.5f)] private float _announceSeconds = 4f;

        private Image _fade;
        private TrialManager _trials;
        private bool _announcePending;

        private void Awake()
        {
            _trials = GetComponent<TrialManager>();

            Canvas canvas = HudLayout.CreateCanvas("Trial Fade", transform, 70);
            _fade = HudLayout.Box(canvas.transform, "Fade", new Color(0f, 0f, 0f, 0f));
            HudLayout.Fill(_fade.rectTransform);
        }

        private void OnEnable()
        {
            _trials.PhaseChanged += HandlePhaseChanged;
        }

        private void OnDisable()
        {
            _trials.PhaseChanged -= HandlePhaseChanged;
            HudMessages.Release(CountdownKey);
        }

        // Read on the next frame, so every synced value of the new phase has arrived.
        private void HandlePhaseChanged()
        {
            _announcePending = true;
        }

        private void Update()
        {
            ScreenFade.Tick(Time.unscaledDeltaTime);
            _fade.color = new Color(0f, 0f, 0f, ScreenFade.Level);

            bool running = _trials.IsSpawned && _trials.Phase != TrialPhase.Inactive;
            if (_announcePending)
            {
                _announcePending = false;
                if (running)
                {
                    HudMessages.AnnounceLines(_trials.Announcement, ToneOf(_trials.Phase), _announceSeconds);
                }
            }

            if (running && _trials.IsCountdown)
            {
                int seconds = Mathf.Max(1, Mathf.CeilToInt(_trials.Remaining));
                HudMessages.Hold(CountdownKey, seconds.ToString(),
                    $"Trial {HudLayout.Roman(_trials.TrialNumber)} begins. Fighting starts at zero.", HudTone.Gold, 50);
            }
            else if (HudMessages.IsHeld(CountdownKey))
            {
                HudMessages.Release(CountdownKey);
            }
        }

        private static HudTone ToneOf(TrialPhase phase)
        {
            switch (phase)
            {
                case TrialPhase.Window1:
                case TrialPhase.Window2:
                    return HudTone.Danger;
                case TrialPhase.Transit1:
                case TrialPhase.Transit2:
                    return HudTone.Calm;
                default:
                    return HudTone.Gold;
            }
        }
    }
}
