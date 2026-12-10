namespace SurvivalGame.Magic
{
    /// <summary>Where a god challenge stands this match.</summary>
    public enum ChallengeStatus : byte
    {
        /// <summary>Not in this trial (or no match): nothing can be done.</summary>
        Dormant,
        /// <summary>Open: anyone may attempt it.</summary>
        Ready,
        /// <summary>Someone is in the middle of it (a timer runs).</summary>
        Active,
        /// <summary>Done this match: the sigil was given and the signal sent.</summary>
        Won,
    }
}
