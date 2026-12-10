using System.Text;
using SurvivalGame.Bots;
using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using SurvivalGame.World;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// The room before a match: who is here and who is ready, the join code with a copy button, and the host's
    /// controls (bots, difficulty, map sections, timers) and the Start button. Esc or "Walk around" closes it so
    /// you can practise in the armory; M brings it back.
    /// </summary>
    public class LobbyScreen : MenuScreen
    {
        private static readonly float[] TimerScales = { 1f, 0.5f, 0.25f };

        private readonly StringBuilder _text = new StringBuilder();
        private Text _code;
        private Button _copy;
        private Text _roster;
        private Button _ready;
        private Button _start;
        private Text _status;
        private GameObject _hostPanel;
        private CycleControl[] _cycles;
        private Button _add;
        private Button _remove;
        private Button _fill;
        private float _nextRefresh;
        private float _copiedUntil;

        public override bool CanGoBack => true;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.45f);
            RectTransform content = UiKit.Window(root, Loc.T("lobby.title"), new Vector2(1500f, 900f), out Image _);

            RectTransform codeRow = UiKit.Row(content, "Code", 18f, 60f);
            _code = UiKit.Label(codeRow, string.Empty, 34, FontStyle.Bold, UiKit.Gold, TextAnchor.MiddleCenter);
            UiKit.SetSize(_code, 700f, 60f);
            _copy = UiKit.MakeButton(codeRow, Loc.T("lobby.copy"), CopyCode, 200f, 56f, 26);

            RectTransform columns = UiKit.Row(content, "Columns", 30f, 560f, TextAnchor.UpperCenter);

            // Left: players.
            RectTransform left = UiKit.Column(columns, "Players", 8f, 14, TextAnchor.UpperLeft);
            UiKit.SetSize(left, 640f, 560f);
            Image leftBox = left.gameObject.AddComponent<Image>();
            leftBox.color = new Color(0f, 0f, 0f, 0.25f);
            leftBox.raycastTarget = false;
            Text playersTitle = UiKit.Label(left, Loc.T("lobby.players"), 30, FontStyle.Bold, UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.SetSize(playersTitle, -1f, 44f);
            _roster = UiKit.Label(left, string.Empty, 28, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);
            _roster.supportRichText = true;
            UiKit.SetSize(_roster, -1f, 440f);

            // Right: host controls.
            RectTransform right = UiKit.Column(columns, "Host", 10f, 14, TextAnchor.UpperCenter);
            UiKit.SetSize(right, 680f, 560f);
            _hostPanel = right.gameObject;
            Text hostTitle = UiKit.Label(right, Loc.T("lobby.hostcontrols"), 30, FontStyle.Bold, UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.SetSize(hostTitle, -1f, 44f);

            CycleControl difficulty = UiKit.CycleRow(right, Loc.T("lobby.difficulty"),
                () => new[] { "Easy", "Normal", "Hard" },
                () => (int)MatchManager.Instance.Bots.Difficulty,
                i => MatchManager.Instance.Bots.Difficulty = (BotDifficulty)i);
            CycleControl sections = UiKit.CycleRow(right, Loc.T("lobby.sections"),
                () => new[] { Loc.T("lobby.sections.auto"), "2", "3", "4", "5", "6", "7", "8" },
                () => MapSections.ForcedCount <= 0 ? 0 : MapSections.ForcedCount - 1,
                i => MapSections.ForcedCount = i == 0 ? 0 : i + 1);
            CycleControl timer = UiKit.CycleRow(right, Loc.T("lobby.timer"),
                () => new[] { Loc.T("lobby.timer.normal"), Loc.T("lobby.timer.short"), Loc.T("lobby.timer.quick") },
                () => NearestScale(TrialManager.Instance != null ? TrialManager.Instance.DurationScale : 1f),
                i =>
                {
                    if (TrialManager.Instance != null)
                    {
                        TrialManager.Instance.DurationScale = TimerScales[i];
                    }
                });
            _cycles = new[] { difficulty, sections, timer };

            RectTransform bots = UiKit.Row(right, "Bots", 10f, 58f);
            _add = UiKit.MakeButton(bots, Loc.T("lobby.addbot"), () => { MatchManager.Instance.Bots.AddBot(); RefreshNow(); }, 210f, 56f, 22);
            _remove = UiKit.MakeButton(bots, Loc.T("lobby.removebot"), () => { MatchManager.Instance.Bots.RemoveBot(); RefreshNow(); }, 210f, 56f, 22);
            _fill = UiKit.MakeButton(bots, Loc.T("lobby.fillbots"), FillBots, 210f, 56f, 22);

            _status = UiKit.Label(content, string.Empty, 26, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(_status, -1f, 40f);

            RectTransform bottom = UiKit.Row(content, "Bottom", 18f, 70f);
            _ready = UiKit.MakeButton(bottom, Loc.T("lobby.readyup"), ToggleReady, 300f, 66f, 28);
            _start = UiKit.MakeButton(bottom, Loc.T("lobby.start"), StartMatch, 360f, 66f, 30, new Color(0.62f, 0.45f, 0.1f));
            UiKit.MakeButton(bottom, Loc.T("lobby.walk"), () => MenuManager.Instance.Pop(), 260f, 66f, 26);
            UiKit.MakeButton(bottom, Loc.T("lobby.leave"), () => MenuManager.Instance.Push<LeaveConfirmScreen>(), 220f, 66f, 26);
            First = _ready;
        }

        public override void OnShown()
        {
            RefreshNow();
        }

        public override void Tick()
        {
            if (Time.unscaledTime >= _nextRefresh)
            {
                RefreshNow();
            }
        }

        private void RefreshNow()
        {
            _nextRefresh = Time.unscaledTime + 0.25f;
            MatchManager match = MatchManager.Instance;
            if (match == null || !match.IsSpawned)
            {
                return;
            }

            bool isHost = match.IsServer;
            bool hasCode = GameSession.JoinCode.Length > 0;
            _code.transform.parent.gameObject.SetActive(hasCode);
            if (hasCode)
            {
                _code.text = Loc.T("lobby.code") + ":   " + GameSession.JoinCode;
                UiKit.SetText(_copy, Time.unscaledTime < _copiedUntil ? Loc.T("lobby.copied") : Loc.T("lobby.copy"));
            }

            // Roster.
            _text.Clear();
            int people = 0;
            int ready = 0;
            PlayerIdentity me = null;
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                bool isReady = player.IsReady || !player.IsBot && player.IsOwnedByServer;
                if (!player.IsBot)
                {
                    people++;
                    if (isReady)
                    {
                        ready++;
                    }
                }

                if (player.IsLocalHuman)
                {
                    me = player;
                }

                string color = isReady ? "#7ed17f" : "#e6a35a";
                _text.Append(player.DisplayName);
                if (player.IsLocalHuman)
                {
                    _text.Append("  <color=#9aa3b2>(").Append(Loc.T("lobby.you")).Append(")</color>");
                }

                if (player.IsBot && !player.DisplayName.Contains("(bot)"))
                {
                    _text.Append("  <color=#9aa3b2>[").Append(Loc.T("lobby.bot")).Append("]</color>");
                }
                else if (player.IsOwnedByServer)
                {
                    _text.Append("  <color=#9aa3b2>[").Append(Loc.T("lobby.host")).Append("]</color>");
                }

                _text.Append("   <color=").Append(color).Append('>')
                    .Append(isReady ? Loc.T("lobby.ready") : Loc.T("lobby.notready")).Append("</color>\n");
            }

            if (_roster.text != _text.ToString())
            {
                _roster.text = _text.ToString();
            }

            // Host panel and buttons.
            _hostPanel.SetActive(isHost);
            _ready.gameObject.SetActive(!isHost && me != null);
            if (me != null)
            {
                UiKit.SetText(_ready, me.IsReady ? Loc.T("lobby.unready") : Loc.T("lobby.readyup"));
            }

            _start.gameObject.SetActive(isHost);
            if (isHost)
            {
                foreach (CycleControl cycle in _cycles)
                {
                    cycle.Refresh();
                }

                UiKit.SetEnabled(_add, match.Bots.CanAddBot);
                UiKit.SetEnabled(_remove, match.Bots.Bots.Count > 0);
                UiKit.SetEnabled(_fill, match.Bots.CanAddBot && PlayerIdentity.All.Count < 4);
                bool everyoneReady = ready >= people;
                bool canStart = match.CanStart && everyoneReady;
                UiKit.SetEnabled(_start, canStart);
                _status.text = !everyoneReady ? Loc.T("lobby.start.wait") : Loc.T("lobby.walk.hint");
            }
            else
            {
                _status.text = Loc.T("lobby.waithost");
            }
        }

        private static int NearestScale(float scale)
        {
            int best = 0;
            for (int i = 1; i < TimerScales.Length; i++)
            {
                if (Mathf.Abs(TimerScales[i] - scale) < Mathf.Abs(TimerScales[best] - scale))
                {
                    best = i;
                }
            }

            return best;
        }

        private void CopyCode()
        {
            GUIUtility.systemCopyBuffer = GameSession.JoinCode;
            _copiedUntil = Time.unscaledTime + 1.5f;
            RefreshNow();
        }

        private void ToggleReady()
        {
            foreach (PlayerIdentity player in PlayerIdentity.All)
            {
                if (player.IsLocalHuman)
                {
                    player.SetReady(!player.IsReady);
                    break;
                }
            }

            RefreshNow();
        }

        private void FillBots()
        {
            BotSpawner botSpawner = MatchManager.Instance.Bots;
            while (PlayerIdentity.All.Count < 4 && botSpawner.AddBot() != null)
            {
            }

            RefreshNow();
        }

        private void StartMatch()
        {
            MatchManager.Instance.StartRound();
            RefreshNow();
        }
    }
}
