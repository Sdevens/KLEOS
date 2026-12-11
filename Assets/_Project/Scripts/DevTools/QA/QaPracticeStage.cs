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
            yield return QaGame.ToTitle(c);
            c.Check("Leaving returns to the title", QaGame.OnTitle);
        }
    }
}
