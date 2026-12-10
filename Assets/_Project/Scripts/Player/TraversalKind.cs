namespace SurvivalGame.Player
{
    /// <summary>A special move that takes over the body for a moment: none, climbing a ladder, mantling or vaulting.</summary>
    public enum TraversalKind : byte
    {
        None = 0,
        Climb = 1,
        Mantle = 2,
        Vault = 3,
    }
}
