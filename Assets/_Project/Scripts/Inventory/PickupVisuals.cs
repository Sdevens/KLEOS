using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// The placeholder look of a pickup: a small gray box that floats, turns and glows, with its
    /// name above it. Looks only.
    /// </summary>
    [RequireComponent(typeof(ItemPickup))]
    public class PickupVisuals : MonoBehaviour
    {
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Renderer _box;
        [SerializeField] private Canvas _labelCanvas;
        [SerializeField] private Text _label;

        [Header("Motion")]
        [SerializeField, Min(0f)] private float _hoverHeight = 0.4f;
        [SerializeField, Min(0f)] private float _bobHeight = 0.08f;
        [SerializeField] private float _turnSpeed = 60f;

        [Header("Glow")]
        [SerializeField] private Color _glowColor = new Color(0.75f, 0.78f, 0.85f);
        [SerializeField, Min(0f)] private float _glowStrength = 0.9f;
        [SerializeField, Min(0f)] private float _pulseSpeed = 3f;

        [Tooltip("The name is hidden beyond this distance from the camera, in meters.")]
        [SerializeField, Min(1f)] private float _labelRange = 18f;

        private ItemPickup _pickup;
        private MaterialPropertyBlock _properties;
        private Transform _camera;
        private float _phase;

        private void Awake()
        {
            _pickup = GetComponent<ItemPickup>();
            _properties = new MaterialPropertyBlock();
            _phase = Random.value * 10f;
        }

        private void OnEnable()
        {
            _pickup.Changed += RefreshLabel;
        }

        private void OnDisable()
        {
            _pickup.Changed -= RefreshLabel;
        }

        private void Start()
        {
            Camera main = Camera.main;
            _camera = main != null ? main.transform : null;
        }

        private void RefreshLabel()
        {
            ItemDefinition item = _pickup.Item;
            if (item == null)
            {
                return;
            }

            _label.text = _pickup.Count > 1 ? $"{item.DisplayName} x{_pickup.Count}" : item.DisplayName;
            _label.color = Color.Lerp(item.Color, Color.white, 0.4f);
        }

        private void LateUpdate()
        {
            float time = Time.time + _phase;
            _box.transform.localPosition = Vector3.up * (_hoverHeight + Mathf.Sin(time * 2f) * _bobHeight);
            _box.transform.localRotation = Quaternion.Euler(0f, time * _turnSpeed, 0f);

            float pulse = 0.75f + 0.25f * Mathf.Sin(time * _pulseSpeed);
            _properties.SetColor(EmissionColor, _glowColor * (_glowStrength * pulse));
            _box.SetPropertyBlock(_properties);

            if (_camera == null)
            {
                return;
            }

            bool isNear = (_camera.position - transform.position).sqrMagnitude <= _labelRange * _labelRange;
            _labelCanvas.enabled = isNear;
            if (isNear)
            {
                _labelCanvas.transform.rotation = _camera.rotation;
            }
        }
    }
}
