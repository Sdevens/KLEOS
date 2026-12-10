using SurvivalGame.Match;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>"Leave the match?" with a warning for the host. Used by the pause menu, lobby and death screen.</summary>
    public class LeaveConfirmScreen : MenuScreen
    {
        private Text _warning;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.6f);
            RectTransform content = UiKit.Window(root, string.Empty, new Vector2(820f, 440f), out Image _);
            Text question = UiKit.Label(content, Loc.T("pause.leave.confirm"), 34, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            UiKit.SetSize(question, -1f, 120f);
            _warning = UiKit.Label(content, string.Empty, 26, FontStyle.Italic, UiKit.Bad, TextAnchor.MiddleCenter);
            UiKit.SetSize(_warning, -1f, 70f);

            RectTransform row = UiKit.Row(content, "Buttons", 20f, 70f);
            Button stay = UiKit.MakeButton(row, Loc.T("pause.no"), () => MenuManager.Instance.Pop(), 300f, 66f, 30);
            UiKit.MakeButton(row, Loc.T("pause.yes"), Leave, 300f, 66f, 30, new Color(0.55f, 0.2f, 0.18f));
            First = stay;
        }

        public override void OnShown()
        {
            MatchManager match = MatchManager.Instance;
            bool hostWithOthers = match != null && match.IsServer && !GameSession.IsOffline && Unity.Netcode.NetworkManager.Singleton != null &&
                Unity.Netcode.NetworkManager.Singleton.ConnectedClientsIds.Count > 1;
            _warning.text = hostWithOthers ? Loc.T("pause.leave.host") : string.Empty;
        }

        private void Leave()
        {
            GameSession.Instance.LeaveToMenu();
        }
    }
}
