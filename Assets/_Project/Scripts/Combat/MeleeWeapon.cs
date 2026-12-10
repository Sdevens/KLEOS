using SurvivalGame.Inventory;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// One weapon's numbers and moveset, saved as an asset so it can be tuned in the Inspector.
    /// Single weapons (dagger, short sword, sword, spear, staff, axe) and dual-wield pairs are
    /// both made from this. The moveset is the list of attacks and the combo order; the poses
    /// inside each attack are placeholder animations that real clips can replace later.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Game/Melee Weapon")]
    public class MeleeWeapon : ScriptableObject
    {
        [Header("Feel (applies to every attack below)")]
        [Tooltip("Swing speed. 1 is as authored, 1.3 is 30% faster, 0.8 is 20% slower.")]
        [SerializeField, Min(0.1f)] private float _swingSpeed = 1f;
        [Tooltip("Width of sideways swings. 1 is as authored, 1.2 is 20% wider.")]
        [SerializeField, Min(0.1f)] private float _arcWidth = 1f;

        [Header("Attacks")]
        [Tooltip("The light attack combo, in order. Click again in time to continue it.")]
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

        [Header("Movement attacks")]
        [Tooltip("Used instead of the light attack when attacking in the air: a downward strike.")]
        [SerializeField] private AttackDefinition _plunge;
        [Tooltip("Used instead of the light attack when attacking while crouched: a low sweep at the legs.")]
        [SerializeField] private AttackDefinition _lowSweep;
        [Tooltip("The kick (X). It breaks blocks and staggers, whichever weapon is in hand.")]
        [SerializeField] private AttackDefinition _kick;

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

        [Header("Reach (meters)")]
        [Tooltip("How far the weapon reaches from the hand. For a pair, this is the main hand.")]
        [SerializeField, Min(0.1f)] private float _bladeLength = 1.2f;
        [Tooltip("Pairs only: reach of the off hand. 0 uses the main hand's.")]
        [SerializeField, Min(0f)] private float _offBladeLength;
        [Tooltip("Extra thickness used for hit checks. Bigger is more forgiving.")]
        [SerializeField, Min(0f)] private float _bladeRadius = 0.15f;

        [Header("Block")]
        [Tooltip("Fraction of damage and knockback a block removes. 0.7 is 70%. Higher is a better block.")]
        [SerializeField, Range(0f, 1f)] private float _blockReduction = 0.7f;
        [Tooltip("Stamina lost for each hit blocked. With less than this left, the block breaks.")]
        [SerializeField, Min(0f)] private float _blockHitCost = 15f;
        [Tooltip("Width of the area a block covers in front of the player, in degrees.")]
        [SerializeField, Range(0f, 360f)] private float _blockAngle = 200f;

        [Header("Special damage rules")]
        [Tooltip("Damage multiplier when hitting a target from behind. 1 for none.")]
        [SerializeField, Min(1f)] private float _backstabMultiplier = 1f;
        [Tooltip("The target's back counts as this wide, in degrees.")]
        [SerializeField, Range(10f, 180f)] private float _backstabAngle = 110f;
        [Tooltip("Targets closer than this take reduced damage (the spear's point does little up close). 0 for none, in meters.")]
        [SerializeField, Min(0f)] private float _closeRange;
        [Tooltip("Damage multiplier inside the close range. 0.5 is half damage.")]
        [SerializeField, Range(0f, 1f)] private float _closeRangeDamage = 0.5f;

        [Header("Character (what makes this weapon play its own way)")]
        [Tooltip("Walking and running speed while this weapon is in hand. 1 is normal, 1.08 is 8% faster.")]
        [SerializeField, Range(0.7f, 1.3f)] private float _moveSpeed = 1f;
        [Tooltip("Multiplies the parry window (how soon before a hit a raised block counts as a parry). 1.5 is 50% longer.")]
        [SerializeField, Range(0.2f, 3f)] private float _parryWindowMultiplier = 1f;
        [Tooltip("Extra stamina a blocker loses to this weapon's hits, as a share of their block cost. 0.8 is 80% more. " +
            "Wears guards down.")]
        [SerializeField, Range(0f, 3f)] private float _guardDamage;
        [Tooltip("Targets at least this far away (flat, in meters) take the sweet-spot bonus: the spear's tip. 0 for none.")]
        [SerializeField, Min(0f)] private float _sweetSpotDistance;
        [Tooltip("Damage multiplier at the sweet spot. 1.25 is 25% more.")]
        [SerializeField, Range(1f, 2f)] private float _sweetSpotDamage = 1.25f;

        [Header("Description (shown in the inventory)")]
        [Tooltip("One line: how this weapon wants to be played.")]
        [SerializeField, TextArea] private string _playstyle;
        [Tooltip("What it is good at. One point per line.")]
        [SerializeField, TextArea(2, 5)] private string _strengths;
        [Tooltip("What it is bad at. One point per line.")]
        [SerializeField, TextArea(2, 5)] private string _weaknesses;

        [Header("Throwing (middle mouse)")]
        [SerializeField] private bool _canThrow;
        [Tooltip("The throwing motion. Its windup is when the weapon leaves the hand; its stamina cost is the cost of a throw.")]
        [SerializeField] private AttackDefinition _throw;
        [SerializeField, Min(0f)] private float _throwDamage = 14f;
        [SerializeField, Min(1f)] private float _throwSpeed = 22f;
        [Tooltip("Gravity on the thrown weapon, in meters per second squared.")]
        [SerializeField, Min(0f)] private float _throwGravity = 6f;
        [Tooltip("The throw stops flying after this long, in seconds.")]
        [SerializeField, Min(0.1f)] private float _throwLifetime = 1.2f;
        [SerializeField] private HitReaction _throwReaction = HitReaction.Flinch;

        [Header("Equip and stow (placeholder animations)")]
        [Tooltip("How long drawing this weapon takes, in seconds. Small weapons about 0.4, big ones about 0.6. " +
            "Taking a hit does not interrupt it.")]
        [SerializeField, Range(0.05f, 2f)] private float _switchTime = 0.5f;
        [Tooltip("Where the weapon sits when stowed on the right side of the body (the belt shows it here). " +
            "Equip animates from here to the rest pose and stow animates back. The left side is mirrored.")]
        [SerializeField] private SwordPose _holsterPose;

        [Header("Poses")]
        [SerializeField] private SwordPose _restPose;
        [SerializeField] private SwordPose _blockPose;

        [Header("Look (gray box)")]
        [Tooltip("The pieces of the placeholder model. Leave empty for a pair, which shows its two weapons.")]
        [SerializeField] private WeaponShapePart[] _shape;

        private AttackDefinition[] _scaled;

        public int LightCount => _lightCombo.Length;
        public int HeavyId => _lightCombo.Length;
        public int RunningChargeId => _lightCombo.Length + 1;
        public int ChopId => _lightCombo.Length + 2;
        public int PlungeId => _lightCombo.Length + 3;
        public int LowSweepId => _lightCombo.Length + 4;
        public int KickId => _lightCombo.Length + 5;
        public int ThrowId => _lightCombo.Length + 6;
        public int AttackCount => _lightCombo.Length + 7;
        public bool CanChop => _canChop;
        public float ChopRange => _chopRange;
        public float TreeDamage => _canChop ? _treeDamage : 0f;
        public float ComboWindow => _comboWindow;
        public float FullChargeTime => _fullChargeTime;
        public float ChargingMoveMultiplier => _chargingMoveMultiplier;
        public float LungeSpeed => _lungeSpeed;
        public float LungeDuration => _lungeDuration;
        /// <summary>
        /// Extra reach every weapon has, in meters. The body got slimmer (collider radius 0.5 to 0.38 m) and hits
        /// measure to the edge of the body, so this gives back the 0.12 m that was lost. Reach is a weapon stat,
        /// not a body one. Weapon models are drawn larger by the same amount (<see cref="VisualScale"/>).
        /// </summary>
        public const float SlimBodyReachBonus = 0.12f;

        /// <summary>How far the main weapon reaches from the hand, including the bonus.</summary>
        public float BladeLength => _bladeLength + SlimBodyReachBonus;

        public float OffBladeLength => (_offBladeLength > 0f ? _offBladeLength : _bladeLength) + SlimBodyReachBonus;

        /// <summary>How much larger the model is drawn than its gray-box shape, so it matches the longer reach.</summary>
        public float VisualScale => (_bladeLength + SlimBodyReachBonus) / _bladeLength;
        public float BladeRadius => _bladeRadius;
        public float BlockReduction => _blockReduction;
        public float BlockHitCost => _blockHitCost;
        public float BlockAngle => _blockAngle;
        public float BackstabMultiplier => _backstabMultiplier;
        public float BackstabAngle => _backstabAngle;
        public float CloseRange => _closeRange;
        public float CloseRangeDamage => _closeRangeDamage;
        public bool CanThrow => _canThrow;
        public float ThrowDamage => _throwDamage;
        public float ThrowSpeed => _throwSpeed;
        public float ThrowGravity => _throwGravity;
        public float ThrowLifetime => _throwLifetime;
        public HitReaction ThrowReaction => _throwReaction;
        public float SwitchTime => _switchTime;
        public float MoveSpeed => _moveSpeed;
        public float ParryWindowMultiplier => _parryWindowMultiplier;
        public float GuardDamage => _guardDamage;
        public float SweetSpotDistance => _sweetSpotDistance;
        public float SweetSpotDamage => _sweetSpotDamage;
        public string Playstyle => _playstyle;
        public string Strengths => _strengths;
        public string Weaknesses => _weaknesses;
        public float SwingSpeed => _swingSpeed;
        public float UnchargedDamage => _unchargedDamage;
        public SwordPose HolsterPose => _holsterPose;
        public SwordPose RestPose => _restPose;
        public SwordPose BlockPose => _blockPose;
        public WeaponShapePart[] Shape => _shape;

        private void OnValidate()
        {
            _scaled = null;
        }

        private void OnEnable()
        {
            _scaled = null;
        }

        /// <summary>
        /// Attacks are numbered: the light combo first, then heavy, running charge, chop,
        /// plunge, low sweep, kick and throw. Each comes with this weapon's swing speed and arc applied.
        /// </summary>
        public AttackDefinition GetAttack(int attackId)
        {
            if (_scaled == null || _scaled.Length != AttackCount)
            {
                _scaled = new AttackDefinition[AttackCount];
                for (int i = 0; i < _scaled.Length; i++)
                {
                    _scaled[i] = GetAuthored(i).Scaled(_swingSpeed, _arcWidth);
                }
            }

            return _scaled[attackId];
        }

        private AttackDefinition GetAuthored(int attackId)
        {
            if (attackId == HeavyId)
            {
                return _heavy;
            }

            if (attackId == RunningChargeId)
            {
                return _runningCharge;
            }

            if (attackId == ChopId)
            {
                return _chop;
            }

            if (attackId == PlungeId)
            {
                return _plunge;
            }

            if (attackId == LowSweepId)
            {
                return _lowSweep;
            }

            if (attackId == ThrowId)
            {
                return _throw;
            }

            return attackId == KickId ? _kick : _lightCombo[attackId];
        }

        /// <summary>Average damage of one light attack (the combo's swings averaged), for the inventory's stat bars.</summary>
        public float AverageLightDamage
        {
            get
            {
                if (LightCount == 0)
                {
                    return 0f;
                }

                float total = 0f;
                for (int i = 0; i < LightCount; i++)
                {
                    total += GetAttack(i).Damage;
                }

                return total / LightCount;
            }
        }

        /// <summary>Light attacks per second through a whole combo, for the inventory's stat bars.</summary>
        public float LightAttacksPerSecond
        {
            get
            {
                if (LightCount == 0)
                {
                    return 0f;
                }

                float seconds = 0f;
                for (int i = 0; i < LightCount; i++)
                {
                    seconds += GetAttack(i).Duration;
                }

                return seconds > 0f ? LightCount / seconds : 0f;
            }
        }

        /// <summary>How far an attack reaches from the hand. Kicks and the like set their own.</summary>
        public float GetReach(AttackDefinition attack, bool isOffHandBlade)
        {
            if (attack.Reach > 0f)
            {
                return attack.Reach + SlimBodyReachBonus;
            }

            return isOffHandBlade ? OffBladeLength : BladeLength;
        }

        /// <summary>Damage for an attack. Charge (0 to 1) only matters for the heavy attack.</summary>
        public float GetDamage(int attackId, float charge)
        {
            float damage = GetAttack(attackId).Damage;
            return attackId == HeavyId ? damage * Mathf.Lerp(_unchargedDamage, 1f, charge) : damage;
        }
    }
}
