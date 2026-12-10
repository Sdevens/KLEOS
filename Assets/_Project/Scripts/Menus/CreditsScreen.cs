using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>Who made the game.</summary>
    public class CreditsScreen : MenuScreen
    {
        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.6f);
            RectTransform content = UiKit.Window(root, Loc.T("credits.title"), new Vector2(900f, 780f), out Image _);
            Text body = UiKit.Label(content, Loc.T("credits.body"), 30, FontStyle.Normal, Color.white, TextAnchor.UpperCenter);
            UiKit.SetSize(body, -1f, 480f);
            Button back = UiKit.MakeButton(content, Loc.T("set.back"), () => MenuManager.Instance.Pop(), 260f, 64f);
            First = back;
        }
    }
}
