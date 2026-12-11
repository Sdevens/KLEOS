using SurvivalGame.Match;
using SurvivalGame.Stats;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// Shown when you die in a match with other fighters: who killed you, then spectate the others (left and
    /// right cycle between them) or leave.
    /// </summary>
    public class DeathScreen : MenuScreen
    {
        private const float WindowWidth = 860f;
        private const float WindowHeight = 432f;
        private const float RaiseBy = 110f;

        private Text _cause;
        private Text _alive;

        public override bool CanGoBack => true;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.35f);

            // Sized to its contents and raised above centre, so the Fates' subtitle under it never covers the card.
            RectTransform content = UiKit.Window(root, string.Empty, new Vector2(WindowWidth, WindowHeight), out Image window);
            window.rectTransform.anchoredPosition = new Vector2(0f, RaiseBy);

            Text title = UiKit.Label(content, Loc.T("death.title"), 76, FontStyle.Bold, UiKit.Bad, TextAnchor.MiddleCenter);
            UiKit.SetSize(title, -1f, 92f);
            Rule(content);

            // Who killed you: up to two lines (long names and weapons wrap), shrinking a little before cutting off.
            _cause = UiKit.Label(content, string.Empty, 34, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            _cause.resizeTextForBestFit = true;
            _cause.resizeTextMinSize = 26;
            _cause.resizeTextMaxSize = 34;
            _cause.verticalOverflow = VerticalWrapMode.Truncate;
            UiKit.SetSize(_cause, -1f, 88f);
            _alive = UiKit.Label(content, string.Empty, 24, FontStyle.Normal, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(_alive, -1f, 34f);
            UiKit.Spacer(content, 4f);

            RectTransform row = UiKit.Row(content, "Buttons", 24f, 68f);
            Button spectate = UiKit.MakeButton(row, Loc.T("death.spectate"), () => MenuManager.Instance.Pop(), 320f, 64f, 28);
            UiKit.MakeButton(row, Loc.T("death.leave"), () => MenuManager.Instance.Push<LeaveConfirmScreen>(), 320f, 64f, 28);
            First = spectate;
        }

        /// <summary>A short gold line under the title.</summary>
        private static void Rule(Transform parent)
        {
            RectTransform row = UiKit.Row(parent, "Rule", 0f, 2f);
            Image line = UiKit.Box(row, "Line", UiKit.GoldDim);
            UiKit.SetSize(line, 360f, 2f);
        }

        public override void OnShown()
        {
            Refresh();
        }

        public override void Tick()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (MatchReport.HasDeath)
            {
                _cause.text = MatchReport.DeathSource.Length > 0
                    ? Loc.F("death.by.with", MatchReport.DeathKiller, MatchReport.DeathSource)
                    : Loc.F("death.by", MatchReport.DeathKiller);
            }
            else
            {
                _cause.text = Loc.T("death.unknown");
            }

            MatchManager match = MatchManager.Instance;
            _alive.text = match != null && match.IsSpawned ? Loc.F("death.alive", match.AliveCount, match.ContestantCount) : string.Empty;
        }
    }
}
