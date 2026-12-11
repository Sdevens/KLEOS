using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// The loading screen: a title, what is being loaded, a gameplay tip and a line of lore. Anything that
    /// loads asks for it with a key and lets go of that key when it is done; it stays up while any key is
    /// held and for at least a short moment, so the tip can be read and it never flickers.
    /// </summary>
    public class LoadingOverlay : MonoBehaviour
    {
        private const float MinimumSeconds = 1.6f;
        private const float FadeSeconds = 0.25f;

        private readonly HashSet<string> _holders = new HashSet<string>();

        private CanvasGroup _group;
        private Text _reason;
        private Text _tip;
        private Text _lore;
        private Text _dots;
        private float _shownAt = -100f;
        private float _alpha;
        private bool _built;

        public static LoadingOverlay Instance { get; private set; }

        public static bool IsShowing => Instance != null && Instance._alpha > 0.01f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            Build();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>Starts (or keeps) the loading screen for this reason. Call <see cref="Release"/> with the same key.</summary>
        public void Hold(string key, string reasonKey)
        {
            if (_holders.Count == 0)
            {
                _shownAt = Time.unscaledTime;
                _tip.text = Loc.T("loading.tip") + ":  " + Loc.RandomTip();
                _lore.text = Loc.RandomLore();
            }

            _holders.Add(key);
            _reason.text = Loc.T(reasonKey);
        }

        public void Release(string key)
        {
            _holders.Remove(key);
        }

        private void Update()
        {
            // Once shown, it also waits for a just-loaded area to finish being dressed (spread over frames).
            bool wanted = _holders.Count > 0 || Time.unscaledTime - _shownAt < MinimumSeconds ||
                          (_alpha > 0.5f && SurvivalGame.World.ArchitectureDresser.Busy);
            float target = wanted ? 1f : 0f;
            _alpha = Mathf.MoveTowards(_alpha, target, Time.unscaledDeltaTime / FadeSeconds);
            _group.alpha = _alpha;
            _group.blocksRaycasts = _alpha > 0.01f;
            _group.gameObject.SetActive(_alpha > 0.001f);
            if (_alpha > 0.001f)
            {
                int dots = (int)(Time.unscaledTime * 2.5f) % 4;
                _dots.text = new string('.', dots);
            }
        }

        private void Build()
        {
            if (_built)
            {
                return;
            }

            _built = true;
            GameObject canvasObject = new GameObject("Loading Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster),
                typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = canvasObject.GetComponent<CanvasGroup>();

            Image background = UiKit.Box(canvasObject.transform, "Background", new Color(0.03f, 0.03f, 0.05f, 1f));
            background.raycastTarget = true;
            UiKit.Stretch(background.rectTransform);

            Text title = UiKit.Label(background.transform, Loc.T("title"), 120, FontStyle.Bold, UiKit.Gold, TextAnchor.MiddleCenter);
            UiKit.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1200f, 160f));

            _reason = UiKit.Label(background.transform, string.Empty, 34, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
            UiKit.Place(_reason.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-20f, 0f), new Vector2(1000f, 60f));
            _dots = UiKit.Label(background.transform, string.Empty, 34, FontStyle.Bold, UiKit.Gold, TextAnchor.MiddleLeft);
            UiKit.Place(_dots.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(520f, 0f), new Vector2(80f, 60f));

            _lore = UiKit.Label(background.transform, string.Empty, 28, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.Place(_lore.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(1300f, 80f));
            _tip = UiKit.Label(background.transform, string.Empty, 26, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
            UiKit.Place(_tip.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(1300f, 60f));

            _group.alpha = 0f;
            _group.gameObject.SetActive(false);
        }
    }
}
