using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Describes an incoming hit. Not tied to players, so mobs and traps can use it too.
    /// </summary>
    public readonly struct HitInfo
    {
        public HitInfo(float damage, Vector3 direction, float knockback, bool breaksBlock, float treeDamage = 0f)
        {
            Damage = damage;
            Direction = direction;
            Knockback = knockback;
            BreaksBlock = breaksBlock;
            TreeDamage = treeDamage;
        }

        public float Damage { get; }

        /// <summary>Flat direction from the attacker towards the target.</summary>
        public Vector3 Direction { get; }

        public float Knockback { get; }

        public bool BreaksBlock { get; }

        /// <summary>How much this hit hurts a tree. Only the axe has any; everything else bounces off.</summary>
        public float TreeDamage { get; }

        public bool Chops => TreeDamage > 0f;
    }
}
