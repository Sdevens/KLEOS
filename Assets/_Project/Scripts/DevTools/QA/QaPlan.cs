using System.Collections.Generic;
using SurvivalGame.Trials;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// The order the suite checks things in, grouped by place and game state so one pass covers the most (see
    /// TEST_PLAN.md): menus, then one solo run from Trial 1 through both tunnels to the Minotaur, then a short bot match
    /// for what only happens with others, then practice. Add a stage here when a feature needs its own pass.
    /// </summary>
    public static class QaPlan
    {
        public static List<QaStage> Stages()
        {
            return new List<QaStage>
            {
                new QaStage("Menus", QaMenusStage.Run, 60f, false),
                new QaStage("Solo Trial 1 world", QaSoloOutskirtsStage.Run, 240f, false),
                new QaStage("World looks", QaWorldLooksStage.Run, 30f, true),
                new QaStage("Solo player systems", QaSoloSystemsStage.Run, 120f, true),
                new QaStage("Window 1, tunnel, merchant", c => QaTunnelStage.Run(c, TunnelGroup.CityWall), 180f, true),
                new QaStage("Solo Trial 2 city", QaCityStage.Run, 150f, true),
                new QaStage("Window 2, colosseum tunnel", c => QaTunnelStage.Run(c, TunnelGroup.Colosseum), 150f, true),
                new QaStage("Solo Trial 3 Minotaur", QaArenaStage.Run, 120f, true),
                new QaStage("Bot match", QaBotMatchStage.Run, 240f, false),
                new QaStage("Practice", QaPracticeStage.Run, 90f, false),
                new QaStage("Performance budgets", QaBudgetStage.Run, 30f, false),
                new QaStage("Look book", QaLookStage.Run, 300f, false, true),
                new QaStage("Performance", QaPerfStage.Run, 600f, false, true),
            };
        }
    }
}
