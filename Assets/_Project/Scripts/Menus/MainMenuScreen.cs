using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>The title screen: KLEOS over the slow camera, and the way into everything else.</summary>
    public class MainMenuScreen : MenuScreen
    {
        private Text _message;

        public override bool CanGoBack => false;

        public override bool DimsWorld => false;

        protected override void Build(RectTransform root)
        {
            Image shade = UiKit.Box(root, "Shade", new Color(0f, 0f, 0f, 0f));
            UiKit.Stretch(shade.rectTransform);
            // Darker on the left where the buttons are, clear on the right.
            Image left = UiKit.Box(root, "Left Shade", new Color(0.02f, 0.02f, 0.04f, 0.72f));
            UiKit.Place(left.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(760f, 1400f));

            Text title = UiKit.Label(root, Loc.T("title"), 150, FontStyle.Bold, UiKit.Gold, TextAnchor.MiddleLeft);
            UiKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(110f, -90f), new Vector2(900f, 190f));
            Text subtitle = UiKit.Label(root, Loc.T("title.sub"), 32, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.Place(subtitle.rectTransform, new Vector2(0f, 1f), new Vector2(118f, -270f), new Vector2(900f, 50f));

            RectTransform column = UiKit.Column(root, "Buttons", 14f, 0, TextAnchor.UpperLeft);
            UiKit.Place(column, new Vector2(0f, 0.5f), new Vector2(120f, -130f), new Vector2(430f, 560f));

            Button play = UiKit.MakeButton(column, Loc.T("main.play"), () => MenuManager.Instance.Push<PlayScreen>(), -1f, 66f, 32);
            UiKit.MakeButton(column, Loc.T("main.practice"), () => GameSession.Instance.StartPractice(), -1f, 66f, 32);
            UiKit.MakeButton(column, Loc.T("main.settings"), () => MenuManager.Instance.Push<SettingsScreen>(), -1f, 66f, 32);
            UiKit.MakeButton(column, Loc.T("main.profile"), () => MenuManager.Instance.Push<ProfileScreen>(), -1f, 66f, 32);
            UiKit.MakeButton(column, Loc.T("main.credits"), () => MenuManager.Instance.Push<CreditsScreen>(), -1f, 66f, 32);
            UiKit.MakeButton(column, Loc.T("main.quit"), Quit, -1f, 66f, 32);
            First = play;

            _message = UiKit.Label(root, string.Empty, 26, FontStyle.Bold, UiKit.Bad, TextAnchor.MiddleLeft);
            UiKit.Place(_message.rectTransform, new Vector2(0f, 0f), new Vector2(120f, 120f), new Vector2(1100f, 80f));

            Text version = UiKit.Label(root, Loc.T("main.version"), 20, FontStyle.Normal, UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.Place(version.rectTransform, new Vector2(0f, 0f), new Vector2(120f, 40f), new Vector2(700f, 36f));

            Text hint = UiKit.Label(root, Loc.T("common.hint.nav"), 20, FontStyle.Normal, UiKit.Muted, TextAnchor.MiddleRight);
            UiKit.Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-50f, 40f), new Vector2(1000f, 36f));
        }

        public override void OnShown()
        {
            _message.text = GameSession.MenuMessage;
            GameSession.MenuMessage = string.Empty;
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
