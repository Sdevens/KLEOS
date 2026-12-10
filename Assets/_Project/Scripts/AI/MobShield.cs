using SurvivalGame.Combat;
using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// A shield on a mob (the Hoplite). Weapon and arrow hits from the front mostly bounce off; hits from the
    /// side or behind, magic, and heavy attacks (which break blocks) get through. So you flank it, break its
    /// guard with a heavy attack, or burn it. The host applies it in <see cref="MobHitTarget"/>.
    /// </summary>
    public class MobShield : MonoBehaviour
    {
        [Tooltip("Hits from inside this many degrees either side of its front are caught by the shield.")]
        [SerializeField, Range(10f, 120f)] private float _coverHalfAngle = 65f;
        [Tooltip("Share of the damage a caught hit still deals.")]
        [SerializeField, Range(0f, 1f)] private float _caughtDamage = 0.15f;
        [Tooltip("Share of the damage a guard-breaking hit deals through the shield.")]
        [SerializeField, Range(0f, 1f)] private float _brokenDamage = 0.7f;

        /// <summary>
        /// True if the shield catches this hit. `damageScale` is how much of the damage gets through;
        /// `guardBroken` means the hit also staggers the mob.
        /// </summary>
        public bool Catches(in HitInfo hit, out float damageScale, out bool guardBroken)
        {
            damageScale = 1f;
            guardBroken = false;
            if (hit.IsMagic)
            {
                return false;
            }

            // The hit travels from the attacker toward us; the attacker is in front when that opposes our forward.
            Vector3 fromAttacker = -hit.Direction;
            fromAttacker.y = 0f;
            if (fromAttacker.sqrMagnitude < 0.0001f ||
                Vector3.Angle(transform.forward, fromAttacker) > _coverHalfAngle)
            {
                return false;
            }

            guardBroken = hit.BreaksBlock || hit.Reaction >= HitReaction.Stagger;
            damageScale = guardBroken ? _brokenDamage : _caughtDamage;
            return true;
        }
    }
}
