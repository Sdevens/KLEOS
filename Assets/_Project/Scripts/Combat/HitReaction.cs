namespace SurvivalGame.Combat
{
    /// <summary>
    /// How hard a hit shoves its victim off balance. Each attack's data says which one it causes.
    /// </summary>
    public enum HitReaction : byte
    {
        /// <summary>No interruption at all.</summary>
        None,

        /// <summary>A tiny interrupt: the victim jolts and loses what they were doing for a moment.</summary>
        Flinch,

        /// <summary>The victim stumbles back and can't act for roughly half a second to a second.</summary>
        Stagger,

        /// <summary>The victim falls and takes longer to get up.</summary>
        Knockdown,
    }

    public static class HitReactionExtensions
    {
        /// <summary>One level weaker. Blocking does this to every reaction.</summary>
        public static HitReaction Reduced(this HitReaction reaction)
        {
            return reaction == HitReaction.None ? HitReaction.None : (HitReaction)((byte)reaction - 1);
        }
    }
}
