using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// A bow's numbers, saved as an asset so they can be tuned in the Inspector.
    /// </summary>
    [CreateAssetMenu(menuName = "Survival Game/Bow Weapon")]
    public class BowWeapon : ScriptableObject
    {
        [Header("Drawing")]
        [Tooltip("Time to reach full draw, in seconds.")]
        [SerializeField, Min(0.05f)] private float _drawTime = 1.2f;
        [Tooltip("Letting go with less draw than this cancels instead of shooting. 0 to 1.")]
        [SerializeField, Range(0f, 1f)] private float _minDraw = 0.2f;
        [Tooltip("Pause after a shot before the next draw can start, in seconds.")]
        [SerializeField, Min(0f)] private float _shotCooldown = 0.35f;
        [Tooltip("Walking speed while drawing. 1 is normal.")]
        [SerializeField, Range(0f, 1f)] private float _drawingMoveMultiplier = 0.55f;
        [Tooltip("Walking speed while aiming without drawing. 1 is normal.")]
        [SerializeField, Range(0f, 1f)] private float _aimingMoveMultiplier = 0.7f;

        [Header("Holding a full draw")]
        [Tooltip("How long a full draw can be held for free, in seconds.")]
        [SerializeField, Min(0f)] private float _freeHoldTime = 2f;
        [Tooltip("Stamina lost per second after that.")]
        [SerializeField, Min(0f)] private float _holdStaminaDrain = 25f;
        [Tooltip("Draw strength left once your arms give out (stamina empty). 0 to 1.")]
        [SerializeField, Range(0f, 1f)] private float _tiredDraw = 0.4f;
        [Tooltip("How long the draw takes to sag to that, in seconds.")]
        [SerializeField, Min(0.05f)] private float _weakenTime = 1f;

        [Header("Accuracy")]
        [Tooltip("Scales this bow's bloom. 1 is normal, higher is less accurate.")]
        [SerializeField, Min(0f)] private float _bloomMultiplier = 1f;

        [Header("Damage")]
        [SerializeField, Min(0f)] private float _minDamage = 8f;
        [SerializeField, Min(0f)] private float _maxDamage = 35f;
        [SerializeField, Min(1f)] private float _headshotMultiplier = 1.5f;
        [Tooltip("Hits this close to the top of a body count as headshots. 0.3 is the top 30%.")]
        [SerializeField, Range(0f, 1f)] private float _headFraction = 0.3f;
        [Tooltip("How hard the target is pushed back, in meters per second.")]
        [SerializeField, Min(0f)] private float _knockback = 2f;

        [Header("Arrow flight")]
        [SerializeField, Min(1f)] private float _minArrowSpeed = 15f;
        [SerializeField, Min(1f)] private float _maxArrowSpeed = 65f;
        [Tooltip("Downward pull on arrows, in meters per second squared.")]
        [SerializeField, Min(0f)] private float _arrowGravity = 2.45f;
        [Tooltip("Arrows that hit nothing disappear after this long, in seconds.")]
        [SerializeField, Min(0.5f)] private float _maxFlightTime = 5f;
        [Tooltip("How long arrows stay stuck where they land, in seconds.")]
        [SerializeField, Min(0f)] private float _stuckTime = 6f;

        public float DrawTime => _drawTime;
        public float MinDamage => _minDamage;
        public float MaxDamage => _maxDamage;
        public float MinDraw => _minDraw;
        public float ShotCooldown => _shotCooldown;
        public float DrawingMoveMultiplier => _drawingMoveMultiplier;
        public float AimingMoveMultiplier => _aimingMoveMultiplier;
        public float FreeHoldTime => _freeHoldTime;
        public float HoldStaminaDrain => _holdStaminaDrain;
        public float BloomMultiplier => _bloomMultiplier;
        public float HeadshotMultiplier => _headshotMultiplier;
        public float HeadFraction => _headFraction;
        public float Knockback => _knockback;
        public float ArrowGravity => _arrowGravity;
        public float MaxFlightTime => _maxFlightTime;
        public float StuckTime => _stuckTime;

        /// <summary>Draw strength from 0 to 1, given how long the string was held and how long tired.</summary>
        public float GetDraw(float heldTime, float tiredTime)
        {
            float draw = Mathf.Clamp01(heldTime / _drawTime);
            return tiredTime > 0f ? Mathf.Lerp(draw, Mathf.Min(draw, _tiredDraw), tiredTime / _weakenTime) : draw;
        }

        public float GetDamage(float draw)
        {
            return Mathf.Lerp(_minDamage, _maxDamage, draw);
        }

        public float GetArrowSpeed(float draw)
        {
            return Mathf.Lerp(_minArrowSpeed, _maxArrowSpeed, draw);
        }
    }
}
