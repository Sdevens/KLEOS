using System.Collections.Generic;
using SurvivalGame.Menus;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The open goals from <see cref="HudJournal"/>, kept on screen in a small list at the top left (zone
    /// <see cref="HudLayout.TrackerPosition"/>): the goal's name in gold, a timer when one runs, and what to do next
    /// under it. It never covers the middle of the screen, so a challenge's instructions stay readable while you fight or
    /// dodge. Hidden under menus. Created by <see cref="HudBootstrap"/>.
    /// </summary>
    public class ObjectiveTracker : MonoBehaviour
    {
        private const int MaxShown = 4;

        private sealed class Row
        {
            public GameObject Root;
            public Image Edge;
            public Text Title;
            public Text Timer;
            public Text Detail;
            public Text Note;
        }

        private readonly List<Row> _rows = new List<Row>();
        private GameObject _panel;
        private Text _more;
        private Text _key;
        private int _shownVersion = -1;
        private string _shownKey = string.Empty;

        private void Awake()
        {
            Canvas canvas = HudLayout.CreateCanvas("Objectives", transform, 41);
            Image panel = HudLayout.ThemedPanel(canvas.transform, "Tracker", HudLayout.PanelSoft);
            HudLayout.Place(panel.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), HudLayout.TrackerPosition,
                new Vector2(HudLayout.TrackerWidth, 0f));
            _panel = panel.gameObject;

            VerticalLayoutGroup column = _panel.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(12, 12, 8, 10);
            column.spacing = 8f;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            ContentSizeFitter fitter = _panel.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Header: "GOALS" and the journal key.
            GameObject header = new GameObject("Header", typeof(RectTransform));
            header.transform.SetParent(_panel.transform, false);
            header.AddComponent<LayoutElement>().preferredHeight = 22f;
            Text caption = HudLayout.Text(header.transform, "Caption", 15, HudLayout.Muted, TextAnchor.MiddleLeft);
            HudLayout.Fill(caption.rectTransform);
            caption.text = "GOALS";
            _key = HudLayout.Text(header.transform, "Journal Key", 14, HudLayout.Muted, TextAnchor.MiddleRight, FontStyle.Normal);
            HudLayout.Fill(_key.rectTransform);

            for (int i = 0; i < MaxShown; i++)
            {
                _rows.Add(MakeRow(_panel.transform, i));
            }

            _more = HudLayout.Text(_panel.transform, "More", 14, HudLayout.Muted, TextAnchor.MiddleLeft, FontStyle.Italic);
            _more.gameObject.AddComponent<LayoutElement>().preferredHeight = 18f;
            _panel.SetActive(false);
        }

        private static Row MakeRow(Transform parent, int index)
        {
            Row row = new Row();
            row.Root = new GameObject("Goal " + (index + 1), typeof(RectTransform));
            row.Root.transform.SetParent(parent, false);
            VerticalLayoutGroup group = row.Root.AddComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(10, 0, 0, 0);
            group.spacing = 2f;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;

            row.Edge = HudLayout.Box(row.Root.transform, "Edge", HudLayout.Gold);
            row.Edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform edge = row.Edge.rectTransform;
            edge.anchorMin = new Vector2(0f, 0f);
            edge.anchorMax = new Vector2(0f, 1f);
            edge.pivot = new Vector2(0f, 0.5f);
            edge.sizeDelta = new Vector2(3f, 0f);
            edge.anchoredPosition = Vector2.zero;

            row.Title = HudLayout.Text(row.Root.transform, "Title", 19, HudLayout.Gold, TextAnchor.UpperLeft);
            row.Timer = HudLayout.Text(row.Root.transform, "Timer", 18, HudLayout.Urgent, TextAnchor.UpperLeft);
            row.Detail = HudLayout.Text(row.Root.transform, "Detail", 16, HudLayout.Parchment, TextAnchor.UpperLeft, FontStyle.Normal);
            row.Note = HudLayout.Text(row.Root.transform, "Note", 14, HudLayout.Calm, TextAnchor.UpperLeft, FontStyle.Italic);
            return row;
        }

        private void Update()
        {
            bool menuOpen = MenuManager.Instance != null && MenuManager.Instance.IsOpen;
            bool show = !menuOpen && HudJournal.Objectives.Count > 0;
            if (_panel.activeSelf != show)
            {
                _panel.SetActive(show);
            }

            string key = KeyNames.Of("Journal", "J");
            if (!show || (_shownVersion == HudJournal.Version && key == _shownKey))
            {
                return;
            }

            _shownVersion = HudJournal.Version;
            _shownKey = key;
            _key.text = $"[{key}] journal";
            IReadOnlyList<HudJournal.Objective> goals = HudJournal.Objectives;
            for (int i = 0; i < _rows.Count; i++)
            {
                Row row = _rows[i];
                bool used = i < goals.Count;
                row.Root.SetActive(used);
                if (!used)
                {
                    continue;
                }

                HudJournal.Objective goal = goals[i];
                Color tone = HudMessages.ColorOf(goal.Tone);
                row.Edge.color = tone;
                row.Title.text = goal.Title;
                row.Title.color = tone;
                row.Timer.text = goal.Timer;
                row.Timer.gameObject.SetActive(!string.IsNullOrEmpty(goal.Timer));
                row.Detail.text = goal.Detail;
                row.Detail.gameObject.SetActive(!string.IsNullOrEmpty(goal.Detail));
                row.Note.text = goal.Note;
                row.Note.gameObject.SetActive(!string.IsNullOrEmpty(goal.Note));
            }

            int hidden = goals.Count - _rows.Count;
            _more.gameObject.SetActive(hidden > 0);
            _more.text = hidden > 0 ? $"+{hidden} more in the journal ({key})" : string.Empty;
        }
    }
}
