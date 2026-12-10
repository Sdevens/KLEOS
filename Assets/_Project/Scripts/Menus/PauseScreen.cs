using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// The Esc menu in a match: resume, settings, leave. In a solo or practice game the world holds still while
    /// it is open; with other people it never pauses (see <see cref="MainMenuFlow"/>).
    /// </summary>
    public class PauseScreen : MenuScreen
    {
        private Text _note;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.4f);
            RectTransform content = UiKit.Window(root, Loc.T("pause.title.live"), new Vector2(680f, 640f), out Image _);
            Button resume = UiKit.MakeButton(content, Loc.T("pause.resume"), () => MenuManager.Instance.Pop(), -1f, 76f, 32);
            UiKit.MakeButton(content, Loc.T("pause.settings"), () => MenuManager.Instance.Push<SettingsScreen>(), -1f, 76f, 32);
            UiKit.MakeButton(content, Loc.T("pause.leave"), () => MenuManager.Instance.Push<LeaveConfirmScreen>(), -1f, 76f, 32);
            _note = UiKit.Label(content, string.Empty, 24, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(_note, -1f, 80f);
            First = resume;
        }

        public override void OnShown()
        {
            _note.text = GameSession.IsOffline ? string.Empty : Loc.T("pause.live");
        }
    }
}
