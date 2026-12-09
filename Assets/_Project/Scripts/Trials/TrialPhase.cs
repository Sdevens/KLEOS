namespace SurvivalGame.Trials
{
    /// <summary>Where the three-trial flow of a match is up to.</summary>
    public enum TrialPhase : byte
    {
        Inactive,
        Trial1,
        Window1,
        Transit1,
        Trial2,
        Window2,
        Transit2,
        Trial3,
        /// <summary>The short wait in the new area, damage off, before Trial 2 begins.</summary>
        Countdown2,
        /// <summary>The short wait in the colosseum, damage off, before Trial 3 begins.</summary>
        Countdown3,
    }
}
