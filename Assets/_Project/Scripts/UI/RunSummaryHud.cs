using SurvivalGame.Economy;
using SurvivalGame.Match;
using SurvivalGame.Trials;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The screen at the end of a solo run: victory over the Minotaur, or the run is over. Shows the furthest
    /// trial, mobs killed, credits and the time. The host has buttons to play again or go back to the lobby.
    /// Builds its own canvas; lives on the Match object. Replaces the lobby panel for solo runs.
    /// </summary>
    public class RunSummaryHud : MonoBehaviour
    {
        private static readonly Color Gold = new Color(0.9f, 0.7f, 0.2f);
        private static readonly Color Muted = new Color(0.62f, 0.65f, 0.72f);

        [SerializeField, Min(0f)] private float _delay = 2.2f;

        private static RunSummaryHud _instance;

        private GameObject _root;
        private Text _title;
        private Text _subtitle;
        private Text _stats;
        private GameObject _buttons;
        private Font _font;
        private float _since;
        private bool _wasFinished;
        private SurvivalGame.Player.PlayerLook _look;

        /// <summary>True while the summary screen is up (the lobby panel waits).</summary>
        public static bool IsShown => _instance != null && _instance._root != null && _instance._root.activeSelf;

        private void Awake()
        {
            _instance = this;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
            _root.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            MatchManager match = MatchManager.Instance;
            TrialManager trials = TrialManager.Instance;
            bool finished = match != null && match.IsSpawned && match.State == MatchState.Finished && trials != null && trials.IsSoloRun;
            if (finished && !_wasFinished)
            {
                _since = Time.unscaledTime;
            }

            _wasFinished = finished;
            bool show = finished && Time.unscaledTime - _since >= _delay;
            if (show != _root.activeSelf)
            {
                _root.SetActive(show);
                if (show)
                {
                    Fill(match, trials);
                    _look = PlayerCredits.Local != null ? PlayerCredits.Local.GetComponent<SurvivalGame.Player.PlayerLook>() : null;
                }

                // The cursor is free while the screen is up, so the buttons can be clicked.
                if (_look != null)
                {
                    _look.SetMenuOpen(this, show);
                }
            }

            if (show)
            {
                _buttons.SetActive(match.IsServer);
            }
        }

        private void Fill(MatchManager match, TrialManager trials)
        {
            bool won = match.LocalPlayerWon;
            _title.text = won ? "VICTORY" : "YOUR RUN IS OVER";
            _title.color = won ? Gold : new Color(0.9f, 0.4f, 0.35f);
            _subtitle.text = won ? "The Minotaur has fallen. The gods will sing of you." : "The gods will remember you.";

            string[] names = { string.Empty, "I - The Outskirts", "II - The City", "III - The Colosseum" };
            int credits = PlayerCredits.Local != null ? PlayerCredits.Local.Credits : 0;
            int seconds = Mathf.RoundToInt(trials.RunDuration);
            _stats.text =
                $"Furthest trial       {names[Mathf.Clamp(trials.RunTrial, 1, 3)]}\n" +
                $"Minotaur             {(won ? "defeated" : "still stands")}\n" +
                $"Monsters slain       {trials.RunKills}\n" +
                $"Credits              {credits}\n" +
                $"Time                 {seconds / 60}:{seconds % 60:00}";
        }

        private void Build()
        {
            GameObject canvasObject = new GameObject("Run Summary", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 70;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            _root = canvasObject;

            Image dim = Image(canvasObject.transform, "Dim", new Color(0f, 0f, 0f, 0.55f));
            Stretch(dim.rectTransform);

            Image window = Image(canvasObject.transform, "Window", new Color(0.06f, 0.06f, 0.09f, 0.95f));
            window.rectTransform.sizeDelta = new Vector2(760f, 560f);
            Outline outline = window.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.6f);
            outline.effectDistance = new Vector2(2f, -2f);

            _title = Label(window.transform, "Title", 54, FontStyle.Bold, Gold, TextAnchor.MiddleCenter);
            Place(_title.rectTransform, new Vector2(0f, 205f), new Vector2(720f, 80f));
            _subtitle = Label(window.transform, "Subtitle", 22, FontStyle.Italic, Muted, TextAnchor.MiddleCenter);
            Place(_subtitle.rectTransform, new Vector2(0f, 140f), new Vector2(720f, 40f));
            _stats = Label(window.transform, "Stats", 26, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            Place(_stats.rectTransform, new Vector2(0f, 10f), new Vector2(560f, 190f));
            _stats.lineSpacing = 1.25f;

            _buttons = new GameObject("Buttons", typeof(RectTransform));
            _buttons.transform.SetParent(window.transform, false);
            Place((RectTransform)_buttons.transform, new Vector2(0f, -200f), new Vector2(700f, 70f));
            MakeButton(_buttons.transform, "Play again", new Vector2(-170f, 0f), new Color(0.62f, 0.45f, 0.1f),
                () => MatchManager.Instance.StartRound());
            MakeButton(_buttons.transform, "Back to lobby", new Vector2(170f, 0f), new Color(0.3f, 0.33f, 0.42f),
                () => MatchManager.Instance.ReturnToLobby());
        }

        private void MakeButton(Transform parent, string text, Vector2 position, Color color, UnityEngine.Events.UnityAction action)
        {
            Image image = Image(parent, text, color);
            image.raycastTarget = true;
            Place(image.rectTransform, position, new Vector2(300f, 60f));
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            Text label = Label(image.transform, "Label", 26, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
        }

        private static Image Image(Transform parent, string name, Color color)
        {
            Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text Label(Transform parent, string name, int size, FontStyle style, Color color, TextAnchor anchor)
        {
            Text text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = _font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
