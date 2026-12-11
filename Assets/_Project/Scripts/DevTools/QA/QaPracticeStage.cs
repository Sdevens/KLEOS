using System.Collections;
using SurvivalGame.Menus;
using SurvivalGame.Trials;
using UnityEngine.SceneManagement;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>Practice: the training yard loads without trials or the island, and leaving returns to the title.</summary>
    public static class QaPracticeStage
    {
        public static IEnumerator Run(QaContext c)
        {
            yield return QaGame.ToTitle(c);
            GameSession.Instance.StartPractice();
            yield return c.WaitUntil(() => SceneManager.GetActiveScene().name == GameSession.PracticeScene && Dev.Player != null, 60f);
            if (!c.Check("Practice loads the training yard", c.LastWaitOk))
            {
                yield break;
            }

            yield return c.WaitReal(1.5f);
            c.Check("No trials in practice", QaGame.Trials == null || QaGame.Trials.Phase == TrialPhase.Inactive);
            c.Check("No island in practice", !QaGame.IsSceneLoaded("Outskirts") && !QaGame.IsSceneLoaded("City"));
            yield return c.Shot("practice");

            // Effects (Step 4): the shared particle effects play on this computer and clear again; blades carry trails.
            c.Check("Weapon trails are attached", Dev.Player.GetComponent<SurvivalGame.Combat.WeaponTrail>() != null);
            UnityEngine.Transform body = Dev.Player.transform;
            UnityEngine.Vector3 front = body.position + UnityEngine.Vector3.up * 1.3f + body.forward * 2f;
            int before = SurvivalGame.Effects.Fx.Alive;
            SurvivalGame.Effects.Fx.Impact(SurvivalGame.Combat.HitOutcome.Hit, front + body.right * -1.2f, body.position, false);
            SurvivalGame.Effects.Fx.Impact(SurvivalGame.Combat.HitOutcome.Blocked, front, body.position, false);
            SurvivalGame.Effects.Fx.Impact(SurvivalGame.Combat.HitOutcome.Parried, front + body.right * 1.2f, body.position, true);
            SurvivalGame.Effects.Fx.Motes(front + UnityEngine.Vector3.down, 20, new UnityEngine.Color(1f, 0.8f, 0.3f));
            yield return c.Frames(2);
            int playing = SurvivalGame.Effects.Fx.Alive;
            c.Check("Hit, block and parry effects play", playing > before + 20, $"{before} -> {playing} particles");
            yield return c.Shot("effects", false);
            yield return c.WaitReal(3f);
            c.Check("Effects clear after playing", SurvivalGame.Effects.Fx.Alive < 10, $"{SurvivalGame.Effects.Fx.Alive} left");
            yield return QaGame.ToTitle(c);
            c.Check("Leaving returns to the title", QaGame.OnTitle);
        }
    }
}
