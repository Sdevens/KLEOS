using SurvivalGame.Match;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Trials
{
    /// <summary>
    /// The trial name and clock at the top of the screen, the big announcements in the middle and the
    /// black dip used by looping tunnels. It builds its own canvas, so nothing needs wiring in a scene.
    /// </summary>
    public class TrialHud : MonoBehaviour
    {
        [SerializeField, Min(0.5f)] private float _announceSeconds = 4f;

        private Text _title;
        private Text _announcement;
        private Text _instruction;
        private Text _countdown;
        private Image _fade;
        private float _announceUntil;
        private TrialManager _trials;
        private PlayerIdentity _local;

        private void Awake()
        {
            _trials = GetComponent<TrialManager>();

            GameObject canvasObject = new GameObject("Trial HUD");
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            _title = MakeText("Title", canvasObject.transform, 34, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 60f));
            _announcement = MakeText("Announcement", canvasObject.transform, 76, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1600f, 300f));

            _instruction = MakeText("Instruction", canvasObject.transform, 28, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(1500f, 50f));
            _countdown = MakeText("Countdown", canvasObject.transform, 96, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800f, 200f));

            GameObject fadeObject = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            fadeObject.transform.SetParent(canvasObject.transform, false);
            _fade = fadeObject.GetComponent<Image>();
            _fade.color = new Color(0f, 0f, 0f, 0f);
            _fade.raycastTarget = false;
            RectTransform rect = fadeObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void OnEnable()
        {
            _trials.PhaseChanged += HandlePhaseChanged;
        }

        private void OnDisable()
        {
            _trials.PhaseChanged -= HandlePhaseChanged;
        }

        private void HandlePhaseChanged()
        {
            _announceUntil = Time.unscaledTime + _announceSeconds;
        }

        private void Update()
        {
            ScreenFade.Tick(Time.unscaledDeltaTime);
            _fade.color = new Color(0f, 0f, 0f, ScreenFade.Level);

            string title = string.Empty;
            string announcement = string.Empty;
            string instruction = string.Empty;
            string countdown = string.Empty;
            if (_trials.IsSpawned && _trials.Phase != TrialPhase.Inactive)
            {
                title = _trials.PhaseTitle;
                if (_trials.HasClock)
                {
                    int seconds = Mathf.CeilToInt(_trials.Remaining);
                    title += $"   {seconds / 60}:{seconds % 60:00}";
                }

                if (Time.unscaledTime < _announceUntil)
                {
                    announcement = _trials.Announcement;
                }

                countdown = _trials.CountdownText;
                MatchManager match = MatchManager.Instance;
                if (match != null && match.State == MatchState.Playing)
                {
                    title += $"   Alive: {match.AliveCount}";
                }

                instruction = _trials.Instruction(FindLocalPlayer());
            }

            if (_title.text != title)
            {
                _title.text = title;
            }

            if (_instruction.text != instruction)
            {
                _instruction.text = instruction;
            }

            if (_countdown.text != countdown)
            {
                _countdown.text = countdown;
            }

            if (_announcement.text != announcement)
            {
                _announcement.text = announcement;
            }
        }

        private PlayerIdentity FindLocalPlayer()
        {
            if (_local != null)
            {
                return _local;
            }

            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (player.IsLocalHuman)
                {
                    _local = player;
                    break;
                }
            }

            return _local;
        }

        private static Text MakeText(string name, Transform parent, int size, TextAnchor anchor,
            Vector2 anchorPoint, Vector2 position, Vector2 dimensions)
        {
            GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorPoint;
            rect.anchorMax = anchorPoint;
            rect.pivot = new Vector2(0.5f, anchorPoint.y);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;

            Text text = textObject.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            textObject.GetComponent<Outline>().effectColor = Color.black;
            return text;
        }
    }
}
