using SurvivalGame.Match;
using SurvivalGame.Menus;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The status panel at the top centre, so it is always clear where the match stands:
    ///   left   : which trial (I, II, III) and the step (FIGHT, GATES OPEN, THE PASSAGE, GET READY), coloured by step
    ///   middle : the clock, with what it counts down to written above it ("gates close in"), red in the last 10 s
    ///   right  : how many are alive, as a row of threads that snap and dangle as players die (the Fates' motif) with
    ///            the number beside it; under it the number that opens the gates early, or "NO FIGHTING" while nobody
    ///            can be hurt
    /// A thin bar under it drains with the clock, and the objective line under that says what to do right now.
    /// With no trial running (lobby, practice) it shows the match's own status line instead. Created by <see cref="HudBootstrap"/>.
    /// </summary>
    public class HudStatusPanel : MonoBehaviour
    {
        private GameObject _panel;
        private Image _accent;
        private Text _trial;
        private Text _step;
        private Text _clockLabel;
        private Text _clock;
        private Text _alive;
        private SurvivalGame.Fates.ThreadRow _threads;
        private Text _peace;
        private Image _timeBack;
        private Image _timeFill;
        private Text _objective;
        private Text _matchStatus;

        private TrialPhase _lastPhase = TrialPhase.Inactive;
        private float _phaseLength;
        private PlayerIdentity _local;

        private void Awake()
        {
            Canvas canvas = HudLayout.CreateCanvas("Status", transform, 40);

            Image panel = HudLayout.ThemedPanel(canvas.transform, "Status Panel");
            HudLayout.Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -HudLayout.StatusTop), HudLayout.StatusSize);
            _panel = panel.gameObject;
            Transform p = panel.transform;

            _accent = HudLayout.Box(p, "Step Colour", HudLayout.Crimson);
            HudLayout.Place(_accent.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero,
                new Vector2(6f, HudLayout.StatusSize.y - 4f));

            _trial = HudLayout.Text(p, "Trial", 26, HudLayout.Gold, TextAnchor.MiddleLeft);
            HudLayout.Place(_trial.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -8f),
                new Vector2(210f, 34f));
            _step = HudLayout.Text(p, "Step", 18, HudLayout.Parchment, TextAnchor.MiddleLeft);
            HudLayout.Place(_step.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 10f),
                new Vector2(210f, 28f));

            _clockLabel = HudLayout.Text(p, "Clock Label", 15, HudLayout.Muted, TextAnchor.MiddleCenter, FontStyle.Normal);
            HudLayout.Place(_clockLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f),
                new Vector2(200f, 20f));
            _clock = HudLayout.Text(p, "Clock", 44, HudLayout.Parchment, TextAnchor.MiddleCenter);
            HudLayout.Place(_clock.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f),
                new Vector2(200f, 54f));

            _alive = HudLayout.Text(p, "Alive", 24, HudLayout.Parchment, TextAnchor.MiddleRight);
            HudLayout.Place(_alive.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -8f),
                new Vector2(200f, 34f));
            _threads = SurvivalGame.Fates.ThreadRow.Create(p, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-54f, -10f),
                new Vector2(150f, 32f));
            _peace = HudLayout.Text(p, "Peace", 15, HudLayout.Calm, TextAnchor.MiddleRight);
            HudLayout.Place(_peace.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 10f),
                new Vector2(220f, 26f));

            _timeBack = HudLayout.Box(canvas.transform, "Time Bar", new Color(0f, 0f, 0f, 0.5f));
            HudLayout.Place(_timeBack.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -(HudLayout.StatusTop + HudLayout.StatusSize.y + 2f)), new Vector2(HudLayout.StatusSize.x, 5f));
            _timeFill = HudLayout.Box(_timeBack.transform, "Fill", HudLayout.Gold);
            HudLayout.Fill(_timeFill.rectTransform);

            _objective = HudLayout.Text(canvas.transform, "Objective", 22, HudLayout.Parchment, TextAnchor.MiddleCenter);
            HudLayout.Place(_objective.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, HudLayout.ObjectiveY), new Vector2(1200f, 32f));

            // Lobby and practice: one line where the panel would be.
            _matchStatus = HudLayout.Text(canvas.transform, "Match Status", 22, HudLayout.Parchment, TextAnchor.MiddleCenter);
            HudLayout.Place(_matchStatus.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -HudLayout.StatusTop - 10f), new Vector2(1000f, 34f));
        }

        private void Update()
        {
            TrialManager trials = TrialManager.Instance;
            bool hasTrial = trials != null && trials.IsSpawned && trials.Phase != TrialPhase.Inactive;
            bool menuOpen = MenuManager.Instance != null && MenuManager.Instance.IsOpen;

            SetActive(_panel, hasTrial && !menuOpen);
            SetActive(_timeBack.gameObject, hasTrial && !menuOpen && trials.HasClock);
            SetActive(_objective.gameObject, hasTrial && !menuOpen && !InventoryPanel.IsShown && !SurvivalGame.Economy.MerchantUi.IsShown);

            string status = hasTrial || menuOpen ? string.Empty : HudMessages.MatchStatus;
            SetText(_matchStatus, status);

            if (!hasTrial)
            {
                _lastPhase = TrialPhase.Inactive;
                return;
            }

            Refresh(trials);
        }

        private void Refresh(TrialManager trials)
        {
            TrialPhase phase = trials.Phase;
            float remaining = trials.Remaining;
            if (phase != _lastPhase || (_phaseLength <= 0f && trials.HasClock))
            {
                _lastPhase = phase;
                _phaseLength = trials.HasClock ? Mathf.Max(remaining, 1f) : 0f;
            }

            Color stepColor = trials.IsPeaceful ? (trials.IsCountdown ? HudLayout.Gold : HudLayout.Urgent) : HudLayout.Crimson;
            if (phase == TrialPhase.Transit1 || phase == TrialPhase.Transit2)
            {
                stepColor = HudLayout.Calm;
            }

            _accent.color = stepColor;
            SetText(_trial, $"TRIAL {HudLayout.Roman(trials.TrialNumber)} <size=16><color=#B8AE98>of III</color></size>");
            SetText(_step, trials.StepLabel);
            _step.color = stepColor;

            if (trials.HasClock)
            {
                int seconds = Mathf.CeilToInt(remaining);
                SetText(_clock, $"{seconds / 60}:{seconds % 60:00}");
                bool hurry = seconds <= 10;
                float pulse = hurry ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 10f) : 1f;
                Color clockColor = hurry ? HudLayout.Crimson : HudLayout.Parchment;
                _clock.color = new Color(clockColor.r, clockColor.g, clockColor.b, pulse);
                _timeFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(remaining / Mathf.Max(1f, _phaseLength)), 1f);
                _timeFill.color = hurry ? HudLayout.Crimson : stepColor;
            }
            else
            {
                SetText(_clock, phase == TrialPhase.Trial3 ? "--" : "...");
                _clock.color = HudLayout.Muted;
            }

            SetText(_clockLabel, trials.HasClock || phase == TrialPhase.Transit1 || phase == TrialPhase.Transit2
                ? trials.ClockLabel : phase == TrialPhase.Trial3 ? "no clock" : string.Empty);

            MatchManager match = MatchManager.Instance;
            int alive = match != null ? match.AliveCount : 0;
            // The threads of the living; the number stays beside them so it can be read at a glance.
            bool solo = trials.IsSoloRun;
            SetActive(_threads.gameObject, !solo);
            if (!solo && match != null)
            {
                _threads.Set(alive, match.ContestantCount);
            }

            SetText(_alive, solo ? "SOLO RUN" : alive.ToString());
            string gates = !solo && trials.EndsAtPlayersLeft > 0 && (phase == TrialPhase.Trial1 || phase == TrialPhase.Trial2)
                ? $"<color=#B8AE98>{alive} alive, gates open at {trials.EndsAtPlayersLeft}</color>"
                : !solo && match != null ? $"<color=#B8AE98>{alive} of {match.ContestantCount} alive</color>" : string.Empty;
            SetText(_peace, trials.IsPeaceful ? "NO FIGHTING" : gates);

            string objective = trials.Instruction(FindLocalPlayer());
            SetText(_objective, objective);
        }

        private PlayerIdentity FindLocalPlayer()
        {
            if (_local != null)
            {
                return _local;
            }

            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (player.IsLocalHuman)
                {
                    _local = player;
                    break;
                }
            }

            return _local;
        }

        private static void SetActive(GameObject target, bool isActive)
        {
            if (target.activeSelf != isActive)
            {
                target.SetActive(isActive);
            }
        }

        private static void SetText(Text label, string value)
        {
            if (label.text != value)
            {
                label.text = value;
            }
        }
    }
}
