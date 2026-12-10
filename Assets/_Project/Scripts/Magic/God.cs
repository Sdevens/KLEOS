namespace SurvivalGame.Magic
{
    /// <summary>
    /// The gods (and heroes) whose sigils carry a spell or a passive blessing. One sigil is one god is one spell.
    /// Add new ones at the end: items store the number.
    /// </summary>
    public enum God : byte
    {
        None,
        Hephaestus,
        Apollo,
        Hermes,
        Demeter,
        Zeus,
        Artemis,
        Athena,
        Ares,
        Poseidon,
        Hades,
        Heracles,
        Atalanta,
        Asclepius,
        Hecate,
    }

    /// <summary>How rare a sigil is. Common ones are everywhere from Trial 1, Rare from Trial 2, a Unique is one per match.</summary>
    public enum SigilClass : byte
    {
        Common,
        Rare,
        Unique,
    }

    /// <summary>
    /// How a spell is cast: hold F for a beam, tap F for a bolt or a tactical effect. A passive is never cast: it
    /// works for as long as its sigil sits in a spell slot (R skips it).
    /// </summary>
    public enum SpellKind : byte
    {
        Beam,
        Bolt,
        Tactical,
        Passive,
    }
}
