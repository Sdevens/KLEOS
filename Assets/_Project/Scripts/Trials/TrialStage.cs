using System;

namespace SurvivalGame.Trials
{
    /// <summary>Which part of the match a spawn zone belongs to.</summary>
    [Flags]
    public enum TrialStage
    {
        None = 0,
        Outskirts = 1,
        City = 2,
        Colosseum = 4,
    }
}
