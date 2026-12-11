using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// Animates a mob from its state: leaning back to wind up, swiping, wobbling when
    /// staggered and falling over when dead. Runs on every computer. Looks only.
    /// </summary>
    [RequireComponent(typeof(MobBrain))]
    [RequireComponent(typeof(MobMelee))]
    [RequireComponent(typeof(CapsuleCollider))]
    public class MobVisuals : MonoBehaviour
    {
        [Tooltip("Parent of everything that tips over. Pivot at the feet.")]
        [SerializeField] private Transform _model;
        [Tooltip("Pivot at the shoulder.")]
        [SerializeField] private Transform _arm;

        [Header("Attack (degrees)")]
        [SerializeField] private float _leanBack = 32f;
        [SerializeField] private float _leanForward = 22f;
        [SerializeField] private Vector3 _armRest = new Vector3(35f, 10f, 0f);
        [SerializeField] private Vector3 _armRaised = new Vector3(-35f, 115f, 0f);
        [SerializeField] private Vector3 _armSwiped = new Vector3(15f, -85f, 0f);

        [Header("Other")]
        [SerializeField] private float _chaseLean = 10f;
        [SerializeField] private float _staggerLean = 25f;
        [SerializeField, Min(0.05f)] private float _fallTime = 0.45f;
        [Tooltip("How quickly it settles between poses.")]
        [SerializeField, Min(0.1f)] private float _blendSpeed = 12f;

        private MobBrain _brain;
        private MobLook _look;
        private MobMelee _melee;
        private CapsuleCollider _collider;

        private void Awake()
        {
            _brain = GetComponent<MobBrain>();
            _melee = GetComponent<MobMelee>();
            _collider = GetComponent<CapsuleCollider>();
            // The creature body over the gray box (looks only).
            _look = GetComponent<MobLook>();
            if (_look == null)
            {
                _look = gameObject.AddComponent<MobLook>();
            }
        }

        private void LateUpdate()
        {
            float time = _brain.StateTime;
            switch (_brain.State)
            {
                case MobState.Attack:
                    PoseAttack(time);
                    break;
                case MobState.Stagger:
                    float wobble = Mathf.Sin(time * 14f) * _staggerLean * 0.4f;
                    Blend(Vector3.zero, Quaternion.Euler(-_staggerLean, 0f, wobble), _armRest);
                    break;
                case MobState.Dead:
                    // A creature body plays its own fall (MobLook); the gray box tips over like a falling tree.
                    if (_look != null && _look.PlaysDeath)
                    {
                        _model.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                        break;
                    }

                    float fall = Mathf.Clamp01(time / _fallTime);
                    fall *= fall;
                    _model.SetLocalPositionAndRotation(Vector3.up * (_collider.radius * fall),
                        Quaternion.Euler(-90f * fall, 0f, 0f));
                    break;
                case MobState.Chase:
                    Blend(Vector3.zero, Quaternion.Euler(_chaseLean, 0f, 0f), _armRest);
                    break;
                default:
                    Blend(Vector3.zero, Quaternion.identity, _armRest);
                    break;
            }
        }

        private void PoseAttack(float time)
        {
            float lean;
            Quaternion arm;

            if (time < _melee.Windup)
            {
                // Leans back early and then holds, so there is a clear moment to react to.
                float t = Mathf.SmoothStep(0f, 1f, time / (_melee.Windup * 0.7f));
                lean = -_leanBack * t;
                arm = Quaternion.Slerp(Quaternion.Euler(_armRest), Quaternion.Euler(_armRaised), t);
            }
            else if (time < _melee.Windup + _melee.Active)
            {
                float t = (time - _melee.Windup) / _melee.Active;
                lean = Mathf.Lerp(-_leanBack, _leanForward, t);
                arm = Quaternion.Slerp(Quaternion.Euler(_armRaised), Quaternion.Euler(_armSwiped), t);
            }
            else
            {
                float t = Mathf.SmoothStep(0f, 1f, (time - _melee.Windup - _melee.Active) / _melee.Recovery);
                lean = Mathf.Lerp(_leanForward, 0f, t);
                arm = Quaternion.Slerp(Quaternion.Euler(_armSwiped), Quaternion.Euler(_armRest), t);
            }

            _model.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(lean, 0f, 0f));
            _arm.localRotation = arm;
        }

        private void Blend(Vector3 position, Quaternion rotation, Vector3 armAngles)
        {
            float t = Time.deltaTime * _blendSpeed;
            _model.SetLocalPositionAndRotation(Vector3.Lerp(_model.localPosition, position, t),
                Quaternion.Slerp(_model.localRotation, rotation, t));
            _arm.localRotation = Quaternion.Slerp(_arm.localRotation, Quaternion.Euler(armAngles), t);
        }
    }
}
