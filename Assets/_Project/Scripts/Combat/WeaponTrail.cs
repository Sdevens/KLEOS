using SurvivalGame.World;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// A short bright arc that follows the blade tip while a swing can hit (from late wind-up to the end of the active
    /// window), so you can read where a swing goes. One per hand; heavy and charged swings are wider and warmer.
    /// Added by <see cref="WeaponVisuals"/> on every computer (looks only). Placeholder art (`vfx_weapon_trail`).
    /// </summary>
    public class WeaponTrail : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float _time = 0.13f;
        [SerializeField, Min(0.01f)] private float _width = 0.16f;
        [SerializeField, Range(0f, 1f)] private float _tipAlong = 0.85f;
        [SerializeField, Min(0f)] private float _leadIn = 0.05f;
        [SerializeField] private Color _lightColor = new Color(1f, 0.97f, 0.88f, 0.55f);
        [SerializeField] private Color _heavyColor = new Color(1f, 0.78f, 0.4f, 0.7f);

        private PlayerCombat _combat;
        private Transform _mainHand;
        private Transform _offHand;
        private TrailRenderer _main;
        private TrailRenderer _off;
        private float _shownLength = -1f;
        private bool _heavyShown;

        public void Init(Transform mainHand, Transform offHand, PlayerCombat combat)
        {
            _mainHand = mainHand;
            _offHand = offHand;
            _combat = combat;
            Material material = ParticleMaterials.Additive();
            _main = Make(mainHand, material);
            _off = Make(offHand, material);
        }

        private TrailRenderer Make(Transform hand, Material material)
        {
            GameObject go = new GameObject("Blade Trail");
            go.transform.SetParent(hand, false);
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.time = _time;
            trail.minVertexDistance = 0.04f;
            trail.emitting = false;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.alignment = LineAlignment.View;
            trail.numCapVertices = 2;
            return trail;
        }

        private void LateUpdate()
        {
            if (_combat == null || _main == null)
            {
                return;
            }

            bool swinging = false;
            bool both = false;
            bool heavy = false;
            if (_combat.Action == CombatAction.Attacking)
            {
                AttackDefinition attack = _combat.CurrentAttack;
                if (attack != null && !attack.IsBodyAttack)
                {
                    float t = _combat.Elapsed;
                    swinging = t >= attack.Windup - _leadIn && t <= attack.ActiveEnd + 0.02f;
                    both = attack.BladeCount == 2;
                    heavy = attack.BreaksBlock || attack.Reaction >= HitReaction.Stagger;
                }
            }

            MeleeWeapon weapon = _combat.Weapon;
            float length = weapon != null ? weapon.BladeLength : 0.8f;
            if (!Mathf.Approximately(length, _shownLength) || heavy != _heavyShown)
            {
                _shownLength = length;
                _heavyShown = heavy;
                // The blade lies along the hand's forward axis (as the holsters do).
                _main.transform.localPosition = new Vector3(0f, 0f, length * _tipAlong);
                float offLength = weapon != null ? weapon.OffBladeLength : length;
                _off.transform.localPosition = new Vector3(0f, 0f, offLength * _tipAlong);
                Style(_main, heavy);
                Style(_off, heavy);
            }

            Set(_main, swinging && _mainHand.gameObject.activeInHierarchy);
            Set(_off, swinging && both && _offHand.gameObject.activeInHierarchy);
        }

        private void Style(TrailRenderer trail, bool heavy)
        {
            Color color = heavy ? _heavyColor : _lightColor;
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            float width = _width * (heavy ? 1.5f : 1f);
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, width), new Keyframe(1f, width * 0.15f));
        }

        private static void Set(TrailRenderer trail, bool on)
        {
            if (trail.emitting == on)
            {
                return;
            }

            if (on)
            {
                // Start clean, so a new swing never connects to where the blade rested.
                trail.Clear();
            }

            trail.emitting = on;
        }
    }
}
