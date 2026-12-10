using System.Collections.Generic;
using SurvivalGame.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// The journal (J): on the left every open goal with its full instructions (challenges you found, the step you
    /// are on, timers), on the right the log of recent messages, newest first, so anything that faded too soon can be
    /// read again. Reads <see cref="HudJournal"/>. It never pauses the game; J or Esc closes it.
    /// </summary>
    public class JournalScreen : MenuScreen
    {
        private const int LogShown = 60;

        private RectTransform _goals;
        private RectTransform _log;
        private InputAction _toggle;
        private int _shownVersion = -1;
        private int _openedFrame;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.45f);
            RectTransform content = UiKit.Window(root, "Journal", new Vector2(1240f, 860f), out Image _);
            _toggle = GameSettings.Actions != null ? GameSettings.Actions.FindAction("Player/Journal") : null;

            RectTransform columns = UiKit.Row(content, "Columns", 24f, 640f, TextAnchor.UpperCenter);
            _goals = Column(columns, "Goals", "OPEN GOALS", UiKit.Gold);
            _log = Column(columns, "Log", "RECENT MESSAGES (newest first)", UiKit.Muted);

            Text hint = UiKit.Label(content, string.Empty, 20, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(hint, -1f, 30f);
            hint.text = "Goals stay here (and at the top left of the screen) until they are done.";
            Button close = UiKit.MakeButton(content, Loc.T("set.back"), () => MenuManager.Instance.Pop(), 260f, 56f, 26);
            First = close;
        }

        private static RectTransform Column(Transform parent, string name, string caption, Color color)
        {
            RectTransform column = UiKit.Column(parent, name, 8f);
            UiKit.SetSize(column, 570f, 640f);
            Text heading = UiKit.Label(column, caption, 22, FontStyle.Bold, color, TextAnchor.MiddleLeft);
            UiKit.SetSize(heading, -1f, 30f);
            ScrollList list = ScrollList.Create(column, 600f, 12f);
            return list.Content;
        }

        public override void OnShown()
        {
            _openedFrame = Time.frameCount;
            _toggle?.Enable();
            _shownVersion = -1;
            Refresh();
        }

        public override void Tick()
        {
            if (_toggle != null && Time.frameCount != _openedFrame && _toggle.WasPressedThisFrame() && !KeybindRow.IsBusy)
            {
                MenuManager.Instance.Pop();
                return;
            }

            Refresh();
        }

        private void Refresh()
        {
            if (_shownVersion == HudJournal.Version)
            {
                return;
            }

            _shownVersion = HudJournal.Version;
            Clear(_goals);
            Clear(_log);

            IReadOnlyList<HudJournal.Objective> goals = HudJournal.Objectives;
            if (goals.Count == 0)
            {
                Line(_goals, "Nothing open. Walk near a god's place to learn its challenge.", 20, FontStyle.Italic, UiKit.Muted);
            }

            foreach (HudJournal.Objective goal in goals)
            {
                Line(_goals, goal.Title, 24, FontStyle.Bold, HudMessages.ColorOf(goal.Tone));
                if (!string.IsNullOrEmpty(goal.Timer))
                {
                    Line(_goals, goal.Timer, 20, FontStyle.Bold, HudLayout.Urgent);
                }

                if (!string.IsNullOrEmpty(goal.Detail))
                {
                    Line(_goals, goal.Detail, 20, FontStyle.Normal, HudLayout.Parchment);
                }

                if (!string.IsNullOrEmpty(goal.Note))
                {
                    Line(_goals, goal.Note, 18, FontStyle.Italic, HudLayout.Calm);
                }

                UiKit.Spacer(_goals, 6f);
            }

            IReadOnlyList<HudJournal.Entry> log = HudJournal.Log;
            if (log.Count == 0)
            {
                Line(_log, "No messages yet.", 20, FontStyle.Italic, UiKit.Muted);
            }

            for (int i = log.Count - 1, shown = 0; i >= 0 && shown < LogShown; i--, shown++)
            {
                HudJournal.Entry entry = log[i];
                Color tone = HudMessages.ColorOf(entry.Tone);
                string hex = ColorUtility.ToHtmlStringRGB(tone);
                Line(_log, $"<color=#{hex}>{HudJournal.Stamp(entry)}</color>  {entry.Text}", 19, FontStyle.Normal, HudLayout.Parchment);
            }
        }

        private static void Line(Transform parent, string text, int size, FontStyle style, Color color)
        {
            Text label = UiKit.Label(parent, text, size, style, color, TextAnchor.UpperLeft);
            label.supportRichText = true;
        }

        private static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Destroy(parent.GetChild(i).gameObject);
            }
        }
    }
}
