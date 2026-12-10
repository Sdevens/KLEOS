using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>A placeholder for cosmetics and stats: a name and a few career numbers kept on this computer.</summary>
    public class ProfileScreen : MenuScreen
    {
        private Text _stats;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.6f);
            RectTransform content = UiKit.Window(root, Loc.T("profile.title"), new Vector2(900f, 780f), out Image _);

            Text name = UiKit.Label(content, Loc.T("profile.name") + ":  " + GameSettings.ProfileName, 36, FontStyle.Bold,
                UiKit.Gold, TextAnchor.MiddleCenter);
            UiKit.SetSize(name, -1f, 70f);
            Text career = UiKit.Label(content, Loc.T("profile.stats"), 30, FontStyle.Bold, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(career, -1f, 50f);
            _stats = UiKit.Label(content, string.Empty, 30, FontStyle.Normal, Color.white, TextAnchor.UpperCenter);
            UiKit.SetSize(_stats, -1f, 230f);
            Text soon = UiKit.Label(content, Loc.T("profile.soon"), 24, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(soon, -1f, 70f);
            Button back = UiKit.MakeButton(content, Loc.T("set.back"), () => MenuManager.Instance.Pop(), 260f, 64f);
            First = back;
        }

        public override void OnShown()
        {
            string[] names = { "-", "I", "II", "III" };
            _stats.text =
                $"{Loc.T("profile.matches")}:  {GameSettings.Matches}\n" +
                $"{Loc.T("profile.wins")}:  {GameSettings.Wins}\n" +
                $"{Loc.T("profile.kills")}:  {GameSettings.TotalKills}\n" +
                $"{Loc.T("profile.best")}:  {names[Mathf.Clamp(GameSettings.DeepestTrial, 0, 3)]}";
        }
    }
}
