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
        private Text _cause;
        private Text _alive;

        public override bool CanGoBack => true;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.35f);
            RectTransform content = UiKit.Window(root, string.Empty, new Vector2(860f, 560f), out Image _);
            Text title = UiKit.Label(content, Loc.T("death.title"), 80, FontStyle.Bold, UiKit.Bad, TextAnchor.MiddleCenter);
            UiKit.SetSize(title, -1f, 110f);
            _cause = UiKit.Label(content, string.Empty, 36, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            UiKit.SetSize(_cause, -1f, 80f);
            _alive = UiKit.Label(content, string.Empty, 26, FontStyle.Normal, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(_alive, -1f, 50f);
            UiKit.Spacer(content, 10f);

            RectTransform row = UiKit.Row(content, "Buttons", 20f, 72f);
            Button spectate = UiKit.MakeButton(row, Loc.T("death.spectate"), () => MenuManager.Instance.Pop(), 340f, 68f, 30);
            UiKit.MakeButton(row, Loc.T("death.leave"), () => MenuManager.Instance.Push<LeaveConfirmScreen>(), 340f, 68f, 30);
            First = spectate;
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
