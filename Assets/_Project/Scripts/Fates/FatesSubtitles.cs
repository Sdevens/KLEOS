using SurvivalGame.Menus;
using SurvivalGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Fates
{
    /// <summary>
    /// The Fates' subtitles: small, lower third, on a soft dark band. The speaker's name in small capitals and the
    /// line in her colour (Clotho silver, Lachesis gold, Atropos crimson, all three pale gold). Fades in and out.
    /// Shown only when Settings > Accessibility > Narration subtitles is on. Drawn above menus, so a line spoken over
    /// the death card or the post-match screen can still be read. Made by <see cref="FatesBootstrap"/>.
    /// </summary>
    public class FatesSubtitles : MonoBehaviour
    {
        private CanvasGroup _group;
        private Image _band;
        private Text _speaker;
        private Text _line;
        private FateLine _shown;

        private void Awake()
        {
            Canvas canvas = HudLayout.CreateCanvas("Fates Subtitles", transform, 150);
            _group = canvas.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _band = HudLayout.Box(canvas.transform, "Band", new Color(0.03f, 0.025f, 0.02f, 0.8f));
            HudLayout.Place(_band.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, HudLayout.SubtitleY),
                new Vector2(HudLayout.SubtitleWidth, 64f));

            _speaker = HudLayout.Text(_band.transform, "Speaker", 14, Color.white, TextAnchor.UpperCenter);
            HudLayout.Place(_speaker.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -5f),
                new Vector2(HudLayout.SubtitleWidth - 40f, 18f));

            _line = HudLayout.Text(_band.transform, "Line", 22, Color.white, TextAnchor.UpperCenter, FontStyle.Italic);
            HudLayout.Place(_line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f),
                new Vector2(HudLayout.SubtitleWidth - 40f, 60f));

            // A dark edge on the words and a nearly opaque band: Atropos' crimson stayed unreadable over the bright
            // arena sand behind the old see-through band.
            foreach (Text text in new[] { _speaker, _line })
            {
                Shadow shadow = text.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
                shadow.effectDistance = new Vector2(1.5f, -1.5f);
            }
        }

        private void Update()
        {
            FateLine line = FatesVoice.Current;
            bool show = line != null && GameSettings.Subtitles;
            float now = Time.unscaledTime;
            float target = 0f;
            if (show)
            {
                if (line != _shown)
                {
                    _shown = line;
                    Fill(line);
                }

                // In over 0.2 s, out over the last 0.35 s.
                target = Mathf.Clamp01(Mathf.Min((now - FatesVoice.CurrentStarted) / 0.2f, (FatesVoice.CurrentUntil - now) / 0.35f));
            }

            _group.alpha = show ? target : Mathf.MoveTowards(_group.alpha, 0f, Time.unscaledDeltaTime * 4f);
        }

        private void Fill(FateLine line)
        {
            Color color = line.Color;
            _speaker.text = Spaced(line.SpeakerName.ToUpperInvariant());
            _speaker.color = new Color(color.r, color.g, color.b, 0.85f);
            _line.text = line.Text;
            _line.color = color;

            // One line of text, or two for long ones.
            float height = _line.preferredHeight > 34f ? 86f : 60f;
            _band.rectTransform.sizeDelta = new Vector2(HudLayout.SubtitleWidth, height);
        }

        // Small capitals, letter-spaced: "L A C H E S I S".
        private static string Spaced(string name)
        {
            return string.Join(" ", name.ToCharArray());
        }
    }
}
