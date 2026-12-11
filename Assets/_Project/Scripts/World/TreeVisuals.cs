using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// How a tree looks: it shakes when chopped, tips over when felled and shrinks out of sight,
    /// then grows back. Looks only.
    /// </summary>
    [RequireComponent(typeof(ChoppableTree))]
    public class TreeVisuals : MonoBehaviour
    {
        [Tooltip("The boxes that make up the tree. Rotated and scaled; the tree object itself stays put.")]
        [SerializeField] private Transform _model;
        [SerializeField, Min(0.05f)] private float _fallTime = 0.7f;
        [Tooltip("How long it lies there before vanishing, in seconds.")]
        [SerializeField, Min(0f)] private float _lieTime = 1.5f;
        [SerializeField, Min(0.05f)] private float _growTime = 1f;
        [SerializeField, Min(0f)] private float _shakeDegrees = 4f;
        [SerializeField, Min(0.05f)] private float _shakeTime = 0.25f;

        private ChoppableTree _tree;
        private float _fallen;
        private float _lying;
        private float _grow = 1f;
        private float _shake;

        private void Awake()
        {
            _tree = GetComponent<ChoppableTree>();
        }

        // The stylized tree replaces the gray-box boxes (looks only; the collider is on this object).
        private void Start()
        {
            TreeLooks.Dress(_model, TreeLooks.SpeciesAt(transform.position));
        }

        private void OnEnable()
        {
            _tree.Struck += HandleStruck;
        }

        private void OnDisable()
        {
            _tree.Struck -= HandleStruck;
        }

        private void HandleStruck()
        {
            _shake = _shakeTime;
        }

        private void LateUpdate()
        {
            bool isFelled = _tree.IsSpawned && _tree.IsFelled;
            if (isFelled)
            {
                _fallen = Mathf.MoveTowards(_fallen, 1f, Time.deltaTime / _fallTime);
                _lying = _fallen >= 1f ? _lying + Time.deltaTime : 0f;
                _grow = 0f;
            }
            else
            {
                // Grows back from a sapling.
                _fallen = 0f;
                _lying = 0f;
                _grow = Mathf.MoveTowards(_grow, 1f, Time.deltaTime / _growTime);
            }

            _shake = Mathf.MoveTowards(_shake, 0f, Time.deltaTime);
            bool isVisible = !isFelled || _lying < _lieTime;
            _model.gameObject.SetActive(isVisible);
            if (!isVisible)
            {
                return;
            }

            // Falls away from where it faces, speeding up like a real tree.
            float tip = 90f * _fallen * _fallen;
            float wobble = Mathf.Sin(_shake * 60f) * _shakeDegrees * (_shake / _shakeTime);
            _model.localRotation = Quaternion.Euler(tip + wobble, 0f, 0f);
            _model.localScale = Vector3.one * Mathf.Max(0.05f, _grow);
        }
    }
}
