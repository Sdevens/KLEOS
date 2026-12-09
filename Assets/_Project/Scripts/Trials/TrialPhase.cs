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
    }
}
