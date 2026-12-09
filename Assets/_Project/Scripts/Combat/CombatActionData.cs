using Unity.Netcode;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// The small message sent over the network when a fighter starts doing something.
    /// </summary>
    public struct CombatActionData : INetworkSerializeByMemcpy
    {
        public CombatAction Action;

        /// <summary>Which attack (see MeleeWeapon.GetAttack). Only used when attacking.</summary>
        public byte AttackId;

        /// <summary>Counts the owner's requests, so a refusal cancels only the action it was about.</summary>
        public byte Sequence;

        /// <summary>Light attacks only: step forward while swinging.</summary>
        public bool Lunge;

        /// <summary>Blocks only: true if block was freshly pressed, rather than held down since earlier.</summary>
        public bool CanParry;

        /// <summary>Idle only: cancels a swing in its windup, or a charge, instead of just lowering a block.</summary>
        public bool Feint;

        /// <summary>Dodge direction in degrees, relative to where the player faces.</summary>
        public float Angle;

        /// <summary>Dodges only: a big flip (from a sprint) instead of a short hop.</summary>
        public bool Flip;

        /// <summary>Dodges only: hop straight up instead of moving.</summary>
        public bool InPlace;

        /// <summary>Heavy attack charge from 0 to 1. Decided by the host.</summary>
        public float Charge;

        /// <summary>Staggered only: how hard the hit was, which sets how the body moves.</summary>
        public HitReaction Reaction;

        /// <summary>Stagger length in seconds.</summary>
        public float Duration;
    }
}
