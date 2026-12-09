namespace SurvivalGame.Match
{
    /// <summary>Where a match is up to.</summary>
    public enum MatchState : byte
    {
        Lobby,
        Countdown,
        Playing,
        Finished,
    }
}
