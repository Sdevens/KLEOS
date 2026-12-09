using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// A melee weapon's numbers, saved as an asset so it can be tuned in the Inspector.
    /// New weapons (like daggers) can be made by duplicating the asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Game/Melee Weapon")]
    public class MeleeWeapon : ScriptableObject
    {
        [Header("Attacks")]
        [Tooltip("The light attack combo, in order.")]
        [SerializeField] private AttackDefinition[] _lightCombo;
        [Tooltip("Damage here is for a full charge.")]
        [SerializeField] private AttackDefinition _heavy;
        [Tooltip("Replaces the light attack while sprinting.")]
        [SerializeField] private AttackDefinition _runningCharge;

        [Header("Chopping (the axe only)")]
        [Tooltip("Lets this weapon chop trees, with its own swing below. Swords leave this off.")]
        [SerializeField] private bool _canChop;
        [Tooltip("Used instead of the light attack when a tree is in front of the player.")]
        [SerializeField] private AttackDefinition _chop;
        [Tooltip("Damage any swing of this weapon does to a tree, whichever attack it is.")]
        [SerializeField, Min(0f)] private float _treeDamage = 34f;
        [Tooltip("A tree this close in front of the player is chopped instead of swung at, in meters.")]
        [SerializeField, Min(0.5f)] private float _chopRange = 2.2f;

        [Header("Combo")]
        [Tooltip("Time after a light attack ends in which the next click continues the combo, in seconds.")]
        [SerializeField, Min(0f)] private float _comboWindow = 0.6f;

        [Header("Heavy charge")]
        [Tooltip("Time to reach full charge, in seconds.")]
        [SerializeField, Min(0.01f)] private float _fullChargeTime = 0.8f;
        [Tooltip("Fraction of heavy damage dealt with no charge.")]
        [SerializeField, Range(0f, 1f)] private float _unchargedDamage = 0.5f;
        [Tooltip("Walking speed while charging. 1 is normal.")]
        [SerializeField, Range(0f, 1f)] private float _chargingMoveMultiplier = 0.5f;

        [Header("Forward lunge (light attacks while moving forward)")]
        [SerializeField, Min(0f)] private float _lungeSpeed = 8f;
        [SerializeField, Min(0f)] private float _lungeDuration = 0.15f;

        [Header("Blade (meters)")]
        [SerializeField, Min(0.1f)] private float _bladeLength = 1.2f;
        [Tooltip("Extra thickness used for hit checks. Bigger is more forgiving.")]
        [SerializeField, Min(0f)] private float _bladeRadius = 0.15f;

        [Header("Poses")]
        [SerializeField] private SwordPose _restPose;
        [SerializeField] private SwordPose _blockPose;

        public int LightCount => _lightCombo.Length;
        public int HeavyId => _lightCombo.Length;
        public int RunningChargeId => _lightCombo.Length + 1;
        public int ChopId => _lightCombo.Length + 2;
        public int AttackCount => _lightCombo.Length + 3;
        public bool CanChop => _canChop;
        public float ChopRange => _chopRange;
        public float TreeDamage => _canChop ? _treeDamage : 0f;
        public float ComboWindow => _comboWindow;
        public float FullChargeTime => _fullChargeTime;
        public float ChargingMoveMultiplier => _chargingMoveMultiplier;
        public float LungeSpeed => _lungeSpeed;
        public float LungeDuration => _lungeDuration;
        public float BladeLength => _bladeLength;
        public float BladeRadius => _bladeRadius;
        public SwordPose RestPose => _restPose;
        public SwordPose BlockPose => _blockPose;

        /// <summary>Attacks are numbered: the light combo first, then heavy, then running charge.</summary>
        public AttackDefinition GetAttack(int attackId)
        {
            if (attackId == HeavyId)
            {
                return _heavy;
            }

            if (attackId == ChopId)
            {
                return _chop;
            }

            return attackId == RunningChargeId ? _runningCharge : _lightCombo[attackId];
        }

        /// <summary>Damage for an attack. Charge (0 to 1) only matters for the heavy attack.</summary>
        public float GetDamage(int attackId, float charge)
        {
            float damage = GetAttack(attackId).Damage;
            return attackId == HeavyId ? damage * Mathf.Lerp(_unchargedDamage, 1f, charge) : damage;
        }
    }
}
