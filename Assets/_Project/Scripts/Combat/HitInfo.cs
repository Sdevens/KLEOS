using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Describes an incoming hit. Not tied to players, so mobs and traps can use it too.
    /// </summary>
    public readonly struct HitInfo
    {
        public HitInfo(float damage, Vector3 direction, float knockback, bool breaksBlock, bool chops = false)
        {
            Damage = damage;
            Direction = direction;
            Knockback = knockback;
            BreaksBlock = breaksBlock;
            Chops = chops;
        }

        public float Damage { get; }

        /// <summary>Flat direction from the attacker towards the target.</summary>
        public Vector3 Direction { get; }

        public float Knockback { get; }

        public bool BreaksBlock { get; }

        /// <summary>True only for the axe's chop. Trees take no damage from anything else.</summary>
        public bool Chops { get; }
    }
}
