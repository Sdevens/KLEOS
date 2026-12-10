using SurvivalGame.Menus;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// Draws <see cref="HudMessages"/>: the banner in the upper middle (a dark band between two gold rules, the title
    /// big, the subtitle under it, fading in and out) and the toasts at the left. Hidden under menus; the banner also
    /// hides while the inventory or the merchant is open. Created by <see cref="HudBootstrap"/>.
    /// </summary>
    public class HudMessageView : MonoBehaviour
    {
        private const float FadeSeconds = 0.25f;

        private CanvasGroup _bannerGroup;
        private Text _title;
        private Text _subtitle;
        private readonly Image[] _toastBacks = new Image[HudLayout.ToastRows];
        private readonly Image[] _toastEdges = new Image[HudLayout.ToastRows];
        private readonly Text[] _toastTexts = new Text[HudLayout.ToastRows];
        private GameObject _toastRoot;
        private HudMessages.Banner _shown;
        private float _shownSince;
        private string _shownTitle;

        private void Awake()
        {
            Canvas canvas = HudLayout.CreateCanvas("Messages", transform, 42);

            Image band = HudLayout.ThemedPanel(canvas.transform, "Banner", new Color(0.05f, 0.04f, 0.035f, 0.62f));
            HudLayout.Place(band.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, HudLayout.BannerY), HudLayout.BannerSize);
            _bannerGroup = band.gameObject.AddComponent<CanvasGroup>();
            _bannerGroup.alpha = 0f;

            _title = HudLayout.Text(band.transform, "Title", 64, HudLayout.Gold, TextAnchor.MiddleCenter);
            HudLayout.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f),
                new Vector2(HudLayout.BannerSize.x - 40f, 100f));
            _title.resizeTextForBestFit = true;
            _title.resizeTextMinSize = 30;
            _title.resizeTextMaxSize = 96;
            _title.horizontalOverflow = HorizontalWrapMode.Wrap;
            _title.verticalOverflow = VerticalWrapMode.Truncate;

            _subtitle = HudLayout.Text(band.transform, "Subtitle", 26, HudLayout.Parchment, TextAnchor.MiddleCenter,
                FontStyle.Normal);
            HudLayout.Place(_subtitle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f),
                new Vector2(HudLayout.BannerSize.x - 60f, 60f));
            _subtitle.resizeTextForBestFit = true;
            _subtitle.resizeTextMinSize = 16;
            _subtitle.resizeTextMaxSize = 28;
            _subtitle.verticalOverflow = VerticalWrapMode.Truncate;

            _toastRoot = new GameObject("Toasts", typeof(RectTransform));
            _toastRoot.transform.SetParent(canvas.transform, false);
            HudLayout.Fill((RectTransform)_toastRoot.transform);
            for (int i = 0; i < HudLayout.ToastRows; i++)
            {
                Image back = HudLayout.Box(_toastRoot.transform, "Toast " + (i + 1), HudLayout.PanelSoft);
                HudLayout.Place(back.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 1f),
                    HudLayout.ToastStart - new Vector2(0f, i * (HudLayout.ToastSize.y + 6f)), HudLayout.ToastSize);
                Image edge = HudLayout.Box(back.transform, "Edge", HudLayout.Gold);
                HudLayout.Place(edge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero,
                    new Vector2(4f, HudLayout.ToastSize.y));
                Text text = HudLayout.Text(back.transform, "Text", 19, HudLayout.Parchment, TextAnchor.MiddleLeft,
                    FontStyle.Normal);
                HudLayout.Fill(text.rectTransform);
                text.rectTransform.offsetMin = new Vector2(14f, 2f);
                text.rectTransform.offsetMax = new Vector2(-8f, -2f);
                // Long notices wrap onto a second line (shrinking a little if they must) instead of running off the box.
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 13;
                text.resizeTextMaxSize = 19;
                _toastBacks[i] = back;
                _toastEdges[i] = edge;
                _toastTexts[i] = text;
                back.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            bool menuOpen = MenuManager.Instance != null && MenuManager.Instance.IsOpen;
            bool busyScreen = menuOpen || InventoryPanel.IsShown || SurvivalGame.Economy.MerchantUi.IsShown;

            UpdateBanner(busyScreen);
            _toastRoot.SetActive(!menuOpen && !SurvivalGame.Economy.MerchantUi.IsShown);
            UpdateToasts();
        }

        private void UpdateBanner(bool hidden)
        {
            HudMessages.Banner banner = HudMessages.Current();
            float now = Time.unscaledTime;
            if (banner != _shown || (banner != null && banner.Title != _shownTitle))
            {
                // A new message pops in; a held one that only changes its words (a countdown) does not fade.
                if (banner != _shown)
                {
                    _shownSince = now;
                }

                _shown = banner;
                _shownTitle = banner != null ? banner.Title : null;
                if (banner != null)
                {
                    _title.text = banner.Title;
                    _title.color = HudMessages.ColorOf(banner.Tone);
                    _subtitle.text = banner.Subtitle;
                    _subtitle.gameObject.SetActive(!string.IsNullOrEmpty(banner.Subtitle));
                    _title.rectTransform.anchoredPosition = string.IsNullOrEmpty(banner.Subtitle)
                        ? new Vector2(0f, -(HudLayout.BannerSize.y - 100f) * 0.5f) : new Vector2(0f, -14f);
                }
            }

            float target = banner != null && !hidden ? 1f : 0f;
            float alpha = Mathf.MoveTowards(_bannerGroup.alpha, target, Time.unscaledDeltaTime / FadeSeconds);

            // Timed messages fade out over their last moment.
            if (banner != null && banner.Key == null && banner.ShownAt >= 0f)
            {
                float left = banner.Seconds - (now - banner.ShownAt);
                alpha = Mathf.Min(alpha, Mathf.Clamp01(left / FadeSeconds));
            }

            _bannerGroup.alpha = alpha;

            // A small pop when a message arrives.
            float pop = 1f + 0.08f * Mathf.Clamp01(1f - (now - _shownSince) / 0.18f);
            _bannerGroup.transform.localScale = new Vector3(pop, pop, 1f);
        }

        private void UpdateToasts()
        {
            var toasts = HudMessages.ActiveToasts;
            float now = Time.unscaledTime;
            for (int i = 0; i < _toastBacks.Length; i++)
            {
                // Newest at the top.
                int index = toasts.Count - 1 - i;
                bool isShown = index >= 0;
                if (_toastBacks[i].gameObject.activeSelf != isShown)
                {
                    _toastBacks[i].gameObject.SetActive(isShown);
                }

                if (!isShown)
                {
                    continue;
                }

                HudMessages.Toast toast = toasts[index];
                Color color = HudMessages.ColorOf(toast.Tone);
                float left = toast.Seconds - (now - toast.ShownAt);
                float alpha = Mathf.Clamp01(left / 0.5f) * Mathf.Clamp01((now - toast.ShownAt) / 0.15f);
                _toastTexts[i].text = toast.Text;
                _toastTexts[i].color = new Color(HudLayout.Parchment.r, HudLayout.Parchment.g, HudLayout.Parchment.b, alpha);
                _toastEdges[i].color = new Color(color.r, color.g, color.b, alpha);
                _toastBacks[i].color = new Color(HudLayout.PanelSoft.r, HudLayout.PanelSoft.g, HudLayout.PanelSoft.b,
                    HudLayout.PanelSoft.a * alpha);
            }
        }
    }
}
