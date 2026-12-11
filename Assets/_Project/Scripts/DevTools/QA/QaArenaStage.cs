using System.Collections;
using System.IO;
using SurvivalGame.AI;
using SurvivalGame.Combat;
using SurvivalGame.Economy;
using SurvivalGame.Match;
using SurvivalGame.Menus;
using SurvivalGame.Player;
using SurvivalGame.Stats;
using SurvivalGame.Trials;
using UnityEngine;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// Solo Trial 3: the Minotaur wakes in the colosseum, fights (it must hurt you), its phases, its death ending the run
    /// as a victory with 300 credits, the post-match screen, and the match stats file.
    /// </summary>
    public static class QaArenaStage
    {
        public static IEnumerator Run(QaContext c)
        {
            if (QaGame.Phase != TrialPhase.Trial3)
            {
                c.Blocked = true;
                c.BlockedReason = "Trial 3 did not start";
                yield break;
            }

            LocalPlayer player = Dev.Player;
            QaWalker.Drive(true);
            Dev.GodMode = true;
            yield return c.WaitUntil(() => MinotaurBoss.Active != null, 15f);
            MinotaurBoss boss = MinotaurBoss.Active;
            if (!c.Check("The Minotaur appears", boss != null))
            {
                yield break;
            }

            c.CheckRange("It stands in the arena", new Vector2(boss.transform.position.x, boss.transform.position.z).magnitude, 0f, 75f, " m from the middle");
            c.Check("No other mobs in solo Trial 3", QaGame.LivingMobs().Count == 1, $"{QaGame.LivingMobs().Count} mobs");
            c.Check("The ring does not shrink in solo", !QaGame.Trials.ArenaClosing && QaGame.Trials.ArenaShrinksIn <= 0f);

            // Let it fight you for real.
            Vector3 near = boss.transform.position + boss.transform.forward * 5f;
            Dev.TeleportTo(Dev.GroundNear(near), boss.transform.eulerAngles.y + 180f);
            Dev.GodMode = false;
            Dev.Refill();
            float full = player.Health.Current;
            yield return c.WaitUntil(() => player.Health.Current < full || player.Health.IsDead, 25f);
            c.Check("The Minotaur attacks and hurts you", c.LastWaitOk, $"health {player.Health.Current:0}, its action {boss.Action}");
            Dev.GodMode = true;
            Dev.Refill();
            yield return c.Shot("boss");

            boss.DevSkipPhase();
            yield return c.WaitUntil(() => boss.Phase >= 2, 8f);
            c.Check("Phase 2 at 66%", boss.Phase >= 2, $"phase {boss.Phase}");
            boss.DevSkipPhase();
            yield return c.WaitUntil(() => boss.Phase >= 3, 8f);
            c.Check("Phase 3 at 33%", boss.Phase >= 3, $"phase {boss.Phase}");
            yield return c.Wait(4f);
            c.Check("Phase 3 calls Spartoi", QaGame.LivingMobs().Count > 1, $"{QaGame.LivingMobs().Count} mobs");

            int credits = player.GetComponent<PlayerCredits>().Credits;
            boss.GetComponent<Health>().Kill();
            yield return c.WaitUntil(() => QaGame.Match.State == MatchState.Finished, 10f);
            c.Check("Killing it wins the solo run", c.LastWaitOk && BossFight.IsDefeated, QaGame.Match.State.ToString());
            c.Check("The Minotaur pays 300 credits", player.GetComponent<PlayerCredits>().Credits - credits >= 300,
                $"{credits} -> {player.GetComponent<PlayerCredits>().Credits}");
            yield return c.WaitUntil(() => QaGame.Menus.IsShown<PostMatchScreen>(), 12f);
            c.Check("The post-match screen shows", c.LastWaitOk);
            yield return c.WaitReal(1f);
            yield return c.Shot("solo_victory");
            c.Check("A match stats file is written", MatchStats.LastFile.Length > 0 && File.Exists(MatchStats.LastFile), MatchStats.LastFile);
            c.Human("Boss fight feel", "Telegraphs readable, Cleave/Slam/Charge fair, openings rewarding, phase roars dramatic.");
        }
    }
}
