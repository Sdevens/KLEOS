using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>Solo, host a match, join a match, and a Quick Match button waiting for matchmaking.</summary>
    public class PlayScreen : MenuScreen
    {
        private Text _hint;
        private Text _error;
        private Button _host;
        private Button _join;
        private Button _solo;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.55f);
            RectTransform content = UiKit.Window(root, Loc.T("play.title"), new Vector2(760f, 760f), out Image _);

            _solo = Option(content, "play.solo", () => GameSession.Instance.StartSolo(), true);
            _host = Option(content, "play.host", HostClicked, true);
            _join = Option(content, "play.join", () => MenuManager.Instance.Push<JoinScreen>(), true);
            Button quick = Option(content, "play.quick", null, false);
            UiKit.SetEnabled(quick, false);
            First = _solo;

            UiKit.Spacer(content, 6f);
            _hint = UiKit.Label(content, string.Empty, 24, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(_hint, -1f, 70f);
            _error = UiKit.Label(content, string.Empty, 24, FontStyle.Bold, UiKit.Bad, TextAnchor.MiddleCenter);
            UiKit.SetSize(_error, -1f, 60f);

            UiKit.Spacer(content, 4f);
            UiKit.MakeButton(content, Loc.T("set.back"), () => MenuManager.Instance.Pop(), 260f, 60f);
        }

        // A disabled button can't be selected, so the hint also shows on pointer hover for Quick Match.
        private Button Option(Transform parent, string key, UnityEngine.Events.UnityAction action, bool enabled)
        {
            Button button = UiKit.MakeButton(parent, Loc.T(key), action, -1f, 76f, 32);
            HintOnSelect hint = button.gameObject.AddComponent<HintOnSelect>();
            hint.Init(() => _hint, Loc.T(key + ".hint"));
            return button;
        }

        public override void OnShown()
        {
            _error.text = string.Empty;
            _hint.text = string.Empty;
        }

        private async void HostClicked()
        {
            _error.text = string.Empty;
            UiKit.SetEnabled(_host, false);
            bool ok = await GameSession.Instance.HostAsync(message =>
            {
                if (this != null)
                {
                    _error.text = message;
                }
            });
            if (this != null)
            {
                UiKit.SetEnabled(_host, true);
            }
        }

        private class HintOnSelect : MonoBehaviour, ISelectHandler, IPointerEnterHandler
        {
            private System.Func<Text> _target;
            private string _text;

            public void Init(System.Func<Text> target, string text)
            {
                _target = target;
                _text = text;
            }

            public void OnSelect(BaseEventData eventData)
            {
                _target().text = _text;
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                _target().text = _text;
            }
        }
    }
}
