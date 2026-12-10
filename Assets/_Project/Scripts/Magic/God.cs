namespace SurvivalGame.Magic
{
    /// <summary>The gods whose sigils carry a spell. One sigil is one god is one spell. Add new gods at the end.</summary>
    public enum God : byte
    {
        None,
        Hephaestus,
        Apollo,
        Hermes,
        Demeter,
        Zeus,
    }

    /// <summary>How rare a sigil is. Common ones are everywhere from Trial 1, Rare from Trial 2, a Unique is one per match.</summary>
    public enum SigilClass : byte
    {
        Common,
        Rare,
        Unique,
    }

    /// <summary>How a spell is cast: hold F for a beam, tap F for a bolt or a tactical effect.</summary>
    public enum SpellKind : byte
    {
        Beam,
        Bolt,
        Tactical,
    }
}
