namespace SurvivalGame.Combat
{
    /// <summary>
    /// Which hand an attack is made with. Only dual-wield movesets use Off and Both; every
    /// other weapon always swings with Main.
    /// </summary>
    public enum AttackHand : byte
    {
        /// <summary>The main (right) hand. Its swing is drawn exactly as authored.</summary>
        Main,

        /// <summary>The off (left) hand. Its swing is authored on the left side of the body.</summary>
        Off,

        /// <summary>Both hands at once. The off hand mirrors the main hand's swing.</summary>
        Both,
    }
}
