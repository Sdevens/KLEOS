namespace SurvivalGame.Combat
{
    /// <summary>
    /// Something on a player that changes hits for a while (spells and blessings: a shield in front, a war cry, a
    /// strength buff). The combat code asks it; it never needs to know where the change comes from. Host only.
    /// </summary>
    public interface IHitModifier
    {
        /// <summary>
        /// An incoming hit: returns true if it is stopped outright (no damage, counts as blocked); otherwise
        /// `damageShare` is what share of its damage still lands (1 = all).
        /// </summary>
        bool TryStopHit(in HitInfo hit, out float damageShare);

        /// <summary>Weapon damage (melee and arrows) this player deals is multiplied by this.</summary>
        float OutgoingWeaponMultiplier { get; }

        /// <summary>True while flinches and staggers do nothing (a knockdown still does).</summary>
        bool ResistsReactions { get; }
    }
}
