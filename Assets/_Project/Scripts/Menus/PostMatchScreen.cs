using System.Collections.Generic;
using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.Stats;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// The end of a match (and of a solo run): the winner, then everyone's placement, kills, damage, credits
    /// earned, trial reached and how they died. Buttons: back to the lobby (host), or the main menu.
    /// </summary>
    public class PostMatchScreen : MenuScreen
    {
        private static readonly float[] ColumnWidths = { 70f, 260f, 90f, 120f, 130f, 110f, 560f };

        private readonly List<GameObject> _rows = new List<GameObject>();
        private Text _title;
        private Text _subtitle;
        private Text _highlight;
        private Text _yours;
        private RectTransform _table;
        private Button _lobby;
        private Text _lobbyLabel;
        private Text _waiting;
        private int _shownVersion = -1;

        public override bool CanGoBack => false;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.6f);
            RectTransform content = UiKit.Window(root, string.Empty, new Vector2(1500f, 1000f), out Image _);

            // The Fates' motif: the match, woven.
            Text tapestry = UiKit.Label(content, Loc.T("post.tapestry"), 34, FontStyle.Bold, UiKit.Gold, TextAnchor.MiddleCenter);
            UiKit.SetSize(tapestry, -1f, 36f);

            _title = UiKit.Label(content, string.Empty, 84, FontStyle.Bold, UiKit.Gold, TextAnchor.MiddleCenter);
            UiKit.SetSize(_title, -1f, 100f);
            _subtitle = UiKit.Label(content, string.Empty, 28, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(_subtitle, -1f, 40f);
            _highlight = UiKit.Label(content, string.Empty, 32, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            UiKit.SetSize(_highlight, -1f, 50f);

            _yours = UiKit.Label(content, string.Empty, 28, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
            UiKit.SetSize(_yours, -1f, 110f);

            _table = UiKit.Column(content, "Table", 4f, 0, TextAnchor.UpperCenter);
            UiKit.SetSize(_table, -1f, 360f);

            _waiting = UiKit.Label(content, string.Empty, 24, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(_waiting, -1f, 34f);

            RectTransform buttons = UiKit.Row(content, "Buttons", 20f, 70f);
            _lobby = UiKit.MakeButton(buttons, Loc.T("post.lobby"), ReturnToLobby, 380f, 66f, 28, new Color(0.62f, 0.45f, 0.1f));
            _lobbyLabel = _lobby.GetComponentInChildren<Text>();
            Button menu = UiKit.MakeButton(buttons, Loc.T("post.menu"), () => GameSession.Instance.LeaveToMenu(), 320f, 66f, 28);
            First = _lobby;
        }

        public override void OnShown()
        {
            _shownVersion = -1;
            Refresh();
        }

        public override void Tick()
        {
            Refresh();
        }

        private void Refresh()
        {
            MatchManager match = MatchManager.Instance;
            if (match == null || !match.IsSpawned)
            {
                return;
            }

            bool isHost = match.IsServer;
            _lobby.gameObject.SetActive(isHost);
            _waiting.text = isHost ? string.Empty : Loc.T("post.waiting");
            UiKit.SetText(_lobby, MatchReport.Solo ? Loc.T("post.again") : Loc.T("post.lobby"));

            if (_shownVersion == MatchReport.Version)
            {
                return;
            }

            _shownVersion = MatchReport.Version;
            Fill(match);
        }

        private void Fill(MatchManager match)
        {
            bool won = match.LocalPlayerWon;
            bool solo = MatchReport.Solo;
            bool draw = MatchReport.Winner.Length == 0;

            if (solo)
            {
                _title.text = won ? Loc.T("post.victory") : Loc.T("post.runover");
                _subtitle.text = won ? Loc.T("post.minotaur.down") : Loc.T("post.minotaur.up");
            }
            else
            {
                _title.text = won ? Loc.T("post.victory") : draw ? Loc.T("post.draw") : Loc.T("post.defeat");
                _subtitle.text = draw ? Loc.T("post.nowinner") : Loc.T("post.winner") + ":  " + MatchReport.Winner;
            }

            _title.color = won ? UiKit.Gold : draw ? Color.white : UiKit.Bad;

            MatchReport.Line winner = null;
            MatchReport.Line mine = null;
            string myName = LocalName();
            foreach (MatchReport.Line line in MatchReport.Lines)
            {
                if (line.Name == MatchReport.Winner && winner == null)
                {
                    winner = line;
                }

                if (line.Name == myName)
                {
                    mine = line;
                }
            }

            _highlight.text = winner != null && !solo
                ? Loc.F("post.highlight", winner.Name, winner.Kills, winner.Damage)
                : string.Empty;

            string[] trials = { string.Empty, Loc.T("trial.1"), Loc.T("trial.2"), Loc.T("trial.3") };
            int seconds = MatchReport.DurationSeconds;
            if (mine != null)
            {
                _yours.text =
                    $"{Loc.T("post.place")}  {mine.Placement}    {Loc.T("post.kills")}  {mine.Kills}" +
                    (solo ? $"    {Loc.T("post.monsters")}  {MatchReport.MobKills}" : string.Empty) +
                    $"    {Loc.T("post.damage")}  {mine.Damage}    {Loc.T("post.credits")}  {mine.Credits}\n" +
                    $"{Loc.T("post.trial")}  {trials[Mathf.Clamp(mine.Trial, 1, 3)]}    {Loc.T("post.time")}  {seconds / 60}:{seconds % 60:00}";
                GameSettings.RecordMatch(won, mine.Kills + mine.MobKills, mine.Trial);
            }
            else
            {
                _yours.text = $"{Loc.T("post.time")}  {seconds / 60}:{seconds % 60:00}";
            }

            foreach (GameObject row in _rows)
            {
                Destroy(row);
            }

            _rows.Clear();
            AddRow(new[] { "#", Loc.T("post.table.player"), Loc.T("post.kills"), Loc.T("post.damage"), Loc.T("post.credits.short"),
                Loc.T("post.trial.short"), Loc.T("post.cause") }, UiKit.Muted, false);
            foreach (MatchReport.Line line in MatchReport.Lines)
            {
                bool isMe = line.Name == myName;
                string cause = line.Survived ? Loc.T("post.survived") :
                    line.KilledWith.Length > 0 ? line.KilledBy + " (" + line.KilledWith + ")" : line.KilledBy;
                string name = line.Name + (line.IsBot && !line.Name.Contains("(bot)") ? "  [" + Loc.T("lobby.bot") + "]" : string.Empty);
                Color color = isMe ? UiKit.Gold : line.Placement == 1 ? UiKit.Good : Color.white;
                AddRow(new[] { line.Placement.ToString(), name, line.Kills.ToString(), line.Damage.ToString(),
                    line.Credits.ToString(), RomanTrial(line.Trial), cause }, color, isMe);
            }
        }

        private static string RomanTrial(int trial)
        {
            return trial >= 3 ? "III" : trial == 2 ? "II" : "I";
        }

        private static string LocalName()
        {
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (player.IsLocalHuman)
                {
                    return player.DisplayName;
                }
            }

            return string.Empty;
        }

        private void AddRow(string[] cells, Color color, bool highlight)
        {
            RectTransform row = UiKit.Row(_table, "Row", 8f, 40f, TextAnchor.MiddleLeft);
            _rows.Add(row.gameObject);
            if (highlight)
            {
                Image back = row.gameObject.AddComponent<Image>();
                back.color = new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.12f);
                back.raycastTarget = false;
            }

            for (int i = 0; i < cells.Length; i++)
            {
                Text cell = UiKit.Label(row, cells[i], 24, FontStyle.Bold, color,
                    i == 1 || i == 6 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
                cell.horizontalOverflow = HorizontalWrapMode.Overflow;
                UiKit.SetSize(cell, ColumnWidths[i], 40f);
            }
        }

        private void ReturnToLobby()
        {
            MatchManager match = MatchManager.Instance;
            if (match == null)
            {
                return;
            }

            if (MatchReport.Solo)
            {
                // A solo run goes straight into the next one.
                match.StartRound();
            }
            else
            {
                match.ReturnToLobby();
            }
        }
    }
}
