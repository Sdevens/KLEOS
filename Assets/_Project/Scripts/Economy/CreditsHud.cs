using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Economy
{
    /// <summary>The player's credits in the top left corner, with a short "+15" that floats up when they rise.</summary>
    public class CreditsHud : MonoBehaviour
    {
        private static readonly Color Gold = new Color(0.95f, 0.75f, 0.25f);

        private Text _total;
        private Text _change;
        private float _changeUntil;
        private PlayerCredits _watching;

        private void Awake()
        {
            GameObject canvasObject = new GameObject("Credits HUD", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 35;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _total = Make("Total", canvasObject.transform, font, 30, new Vector2(30f, -30f));
            _change = Make("Change", canvasObject.transform, font, 24, new Vector2(30f, -66f));
            _total.text = string.Empty;
            _change.text = string.Empty;
        }

        private static Text Make(string name, Transform parent, Font font, int size, Vector2 position)
        {
            Text text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = Gold;
            text.alignment = TextAnchor.UpperLeft;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(400f, 40f);
            rect.anchoredPosition = position;
            Shadow shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            return text;
        }

        private void Update()
        {
            PlayerCredits local = PlayerCredits.Local;
            if (local != _watching)
            {
                if (_watching != null)
                {
                    _watching.Changed -= HandleChanged;
                }

                _watching = local;
                if (_watching != null)
                {
                    _watching.Changed += HandleChanged;
                }
            }

            _total.text = local != null ? $"{local.Credits} credits" : string.Empty;
            if (Time.unscaledTime > _changeUntil)
            {
                _change.text = string.Empty;
            }
        }

        private void HandleChanged(int total, int change)
        {
            if (change == 0)
            {
                return;
            }

            _change.text = change > 0 ? $"+{change}" : change.ToString();
            _change.color = change > 0 ? new Color(0.6f, 0.95f, 0.6f) : new Color(1f, 0.55f, 0.45f);
            _changeUntil = Time.unscaledTime + 2f;
        }
    }
}
