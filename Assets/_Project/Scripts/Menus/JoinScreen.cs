using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>Type a friend's join code.</summary>
    public class JoinScreen : MenuScreen
    {
        private InputField _field;
        private Text _status;
        private Button _join;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.55f);
            RectTransform content = UiKit.Window(root, Loc.T("join.title"), new Vector2(760f, 560f), out Image _);

            Text prompt = UiKit.Label(content, Loc.T("join.prompt"), 28, FontStyle.Normal, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(prompt, -1f, 50f);

            Image box = UiKit.Box(content, "Code", new Color(0.12f, 0.13f, 0.18f, 1f));
            box.raycastTarget = true;
            UiKit.Frame(box, UiKit.GoldDim);
            UiKit.SetSize(box, -1f, 84f);
            _field = box.gameObject.AddComponent<InputField>();
            Text text = UiKit.Label(box.transform, string.Empty, 46, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            UiKit.Stretch(text.rectTransform, 8f);
            Text placeholder = UiKit.Label(box.transform, Loc.T("join.placeholder"), 46, FontStyle.Bold,
                new Color(1f, 1f, 1f, 0.2f), TextAnchor.MiddleCenter);
            UiKit.Stretch(placeholder.rectTransform, 8f);
            _field.textComponent = text;
            _field.placeholder = placeholder;
            _field.targetGraphic = box;
            _field.characterLimit = 12;
            _field.contentType = InputField.ContentType.Alphanumeric;
            _field.onValueChanged.AddListener(value =>
            {
                string upper = value.ToUpperInvariant();
                if (upper != value)
                {
                    _field.SetTextWithoutNotify(upper);
                }
            });
            _field.onSubmit.AddListener(_ => Join());
            First = _field;

            _status = UiKit.Label(content, string.Empty, 26, FontStyle.Bold, UiKit.Bad, TextAnchor.MiddleCenter);
            UiKit.SetSize(_status, -1f, 70f);

            _join = UiKit.MakeButton(content, Loc.T("join.go"), Join, -1f, 70f, 32);
            UiKit.MakeButton(content, Loc.T("set.back"), () => MenuManager.Instance.Pop(), 260f, 60f);
        }

        public override void OnShown()
        {
            _status.text = string.Empty;
            _field.text = string.Empty;
        }

        private async void Join()
        {
            string code = _field.text.Trim().ToUpperInvariant();
            if (code.Length == 0)
            {
                _status.text = Loc.T("join.empty");
                return;
            }

            _status.text = string.Empty;
            UiKit.SetEnabled(_join, false);
            await GameSession.Instance.JoinAsync(code, message =>
            {
                if (this != null)
                {
                    _status.text = message;
                }
            });
            if (this != null)
            {
                UiKit.SetEnabled(_join, true);
            }
        }
    }
}
