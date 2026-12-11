using System.Collections;
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Bots;
using SurvivalGame.Combat;
using SurvivalGame.Match;
using SurvivalGame.Menus;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using SurvivalGame.UI;
using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// What only happens with other fighters, using an offline lobby and 3 bots: the lobby, 4 sections, mob damage
    /// halved, bots moving, deaths and the early end of Trial 1, bots finding a tunnel in the window, your death card,
    /// and a bot winning (the Tapestry).
    /// </summary>
    public static class QaBotMatchStage
    {
        private const int Bots = 3;

        public static IEnumerator Run(QaContext c)
        {
            yield return QaGame.ToTitle(c);
            GameSession.Instance.StartOfflineLobby();
            yield return c.WaitUntil(() => QaGame.Match != null && QaGame.Match.IsSpawned && QaGame.Match.State == MatchState.Lobby && Dev.Player != null, 60f);
            if (!c.Check("The offline lobby opens", c.LastWaitOk))
            {
                yield break;
            }

            for (int i = 0; i < Bots; i++)
            {
                QaGame.Match.Bots.AddBot();
            }

            yield return c.WaitReal(1f);
            yield return c.WaitUntil(() => QaGame.Menus.IsShown<LobbyScreen>(), 5f);
            c.Check("The lobby screen shows", c.LastWaitOk);
            yield return c.Shot("lobby");
            c.Check("The host can start with bots", QaGame.Match.CanStart, $"{PlayerIdentity.All.Count} in the room");
            QaGame.Match.StartRound();
            yield return c.WaitUntil(() => QaGame.Match.State == MatchState.Playing && QaGame.Phase == TrialPhase.Trial1, 45f);
            if (!c.Check("The match starts with bots", c.LastWaitOk, $"{QaGame.Match.State} {QaGame.Phase}"))
            {
                yield break;
            }

            MatchManager match = QaGame.Match;
            TrialManager trials = QaGame.Trials;
            Dev.GodMode = true;
            QaWalker.Drive(true);
            c.Check("4 contestants", match.ContestantCount == Bots + 1, $"{match.ContestantCount}");
            c.Check("4 characters open 4 sections", MapSections.Count == Bots + 1, $"{MapSections.Count}");
            c.Check("Not a solo run", !match.IsSolo && !trials.IsSoloRun);
            c.Check("Mob damage halved with others", MobLethality.IsMultiplayer);
            c.CheckRange("Trial 1 ends early at", trials.EndsAtPlayersLeft, 2, 3, " left");

            Dictionary<BotBrain, Vector3> start = new Dictionary<BotBrain, Vector3>();
            foreach (BotBrain bot in match.Bots.Bots)
            {
                start[bot] = bot.transform.position;
            }

            c.Fast();
            yield return c.Wait(12f);
            int moved = 0;
            foreach (KeyValuePair<BotBrain, Vector3> pair in start)
            {
                moved += pair.Key != null && Vector3.Distance(pair.Key.transform.position, pair.Value) > 3f ? 1 : 0;
            }

            c.Check("Bots move about", moved == Bots, $"{moved} of {Bots}");
            yield return c.Shot("bots_trial1");

            Dev.KillBots(1);
            yield return c.WaitUntil(() => match.AliveCount == Bots, 5f);
            c.Check("A death lowers the alive count", c.LastWaitOk, $"{match.AliveCount} alive");
            c.Check("Your own death card does not show for a bot's death", !QaGame.Menus.IsShown<DeathScreen>());

            int needed = match.AliveCount - trials.EndsAtPlayersLeft;
            Dev.KillBots(needed);
            yield return c.WaitUntil(() => QaGame.Phase == TrialPhase.Window1, 8f);
            c.Check("Enough deaths open the gates early", c.LastWaitOk, $"{match.AliveCount} alive, phase {QaGame.Phase}");

            // You wait inside a tunnel; the bots must find one on their own before the window ends.
            Tunnel yours = QaGame.ReachableTunnel(TunnelGroup.CityWall, Dev.Position);
            if (yours != null)
            {
                Dev.TeleportTo(yours.transform.TransformPoint(0f, 0f, 9f), yours.transform.eulerAngles.y);
            }

            int botsAlive = match.AliveCount - 1;
            yield return c.WaitUntil(() => QaGame.Phase != TrialPhase.Window1, 70f);
            c.Check("Living bots reach a tunnel in time", QaGame.Phase == TrialPhase.Transit1 && match.AliveCount == botsAlive + 1,
                $"phase {QaGame.Phase}, alive {match.AliveCount} (was {botsAlive + 1})");

            Dev.GodMode = false;
            Dev.KillMe();
            yield return c.WaitUntil(() => QaGame.Menus.IsShown<DeathScreen>(), 8f);
            c.Check("Your death shows the death card", c.LastWaitOk);
            yield return c.WaitReal(0.8f);
            yield return c.Shot("death_card");
            DeathScreen card = Object.FindAnyObjectByType<DeathScreen>();
            Transform window = card != null ? card.Root.Find("Window") : null;
            if (c.Check("Death card window found", window != null))
            {
                // Its bottom edge must stay above the top of the Fates' subtitle band (1080p, from the bottom).
                Vector3[] corners = new Vector3[4];
                ((RectTransform)window).GetWorldCorners(corners);
                float bottom = corners[0].y / Screen.height * 1080f;
                float bandTop = HudLayout.SubtitleY + 64f;
                c.Check("Death card stays clear of the subtitles", bottom >= bandTop, $"card bottom {bottom:0}, subtitles top {bandTop:0}");
            }

            Dev.KillBots(match.AliveCount - 1);
            yield return c.WaitUntil(() => match.State == MatchState.Finished, 10f);
            c.Check("The last one standing wins", c.LastWaitOk && match.WinnerName.Length > 0, match.WinnerName);
            yield return c.WaitUntil(() => QaGame.Menus.IsShown<PostMatchScreen>(), 12f);
            c.Check("The Tapestry (post-match) shows", c.LastWaitOk);
            yield return c.WaitReal(1f);
            yield return c.Shot("tapestry");
            c.Normal();
            c.Human("Multiplayer by hand", "Two editors (Multiplayer Play Mode): movement, combat, the intro and narration match on both.");
        }
    }
}
