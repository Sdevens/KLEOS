namespace SurvivalGame.Fates
{
    /// <summary>Who speaks a line: one of the three sisters, or all three together (overlapping voices).</summary>
    public enum FateSpeaker : byte
    {
        Clotho,
        Lachesis,
        Atropos,
        All,
    }

    /// <summary>Who hears a line: everyone, one player, or those still outside a tunnel.</summary>
    public enum FateAudience : byte
    {
        All,
        You,
        Outside,
    }

    /// <summary>
    /// What wins when lines compete. Critical (instructions, timers) always gets through; dramatic (deaths, claims,
    /// trial changes) and flavor share the "one line about every 10 s" limit.
    /// </summary>
    public enum FatePriority : byte
    {
        Flavor,
        Dramatic,
        Critical,
    }
}
