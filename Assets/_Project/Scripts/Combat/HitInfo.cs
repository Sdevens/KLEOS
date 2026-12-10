using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Describes an incoming hit. Not tied to players, so mobs and traps can use it too.
    /// </summary>
    public readonly struct HitInfo
    {
        public HitInfo(float damage, Vector3 direction, float knockback, bool breaksBlock, float treeDamage = 0f,
            HitReaction reaction = HitReaction.None, bool isMagic = false, float guardDamage = 0f, bool isRanged = false)
        {
            IsMagic = isMagic;
            IsRanged = isRanged;
            GuardDamage = guardDamage;
            Damage = damage;
            Direction = direction;
            Knockback = knockback;
            BreaksBlock = breaksBlock;
            TreeDamage = treeDamage;
            Reaction = reaction;
        }

        public float Damage { get; }

        /// <summary>Flat direction from the attacker towards the target.</summary>
        public Vector3 Direction { get; }

        public float Knockback { get; }

        public bool BreaksBlock { get; }

        /// <summary>How much this hit hurts a tree. Only the axe has any; everything else bounces off.</summary>
        public float TreeDamage { get; }

        /// <summary>How hard this hit throws the victim off balance.</summary>
        public HitReaction Reaction { get; }

        public bool Chops => TreeDamage > 0f;

        /// <summary>Spells: they can be dodged, but never parried, and a weapon block only takes part of them away.</summary>
        public bool IsMagic { get; }

        /// <summary>Arrows and thrown weapons: a shield spell (Athena's Aegis) stops them.</summary>
        public bool IsRanged { get; }

        /// <summary>
        /// Extra stamina a blocker loses to this hit, as a share of their block cost (0.8 = 80% more). Heavy weapons
        /// such as the staff wear a guard down.
        /// </summary>
        public float GuardDamage { get; }
    }
}
