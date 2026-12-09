using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Inventory
{
    /// <summary>
    /// How a pickup looks: the item's model floating and turning over a glowing gray plate, with
    /// its name above. It flies in an arc when thrown and swells when E would take it.
    /// Looks only.
    /// </summary>
    [RequireComponent(typeof(ItemPickup))]
    public class PickupVisuals : MonoBehaviour
    {
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [Tooltip("The flat glowing plate under the item.")]
        [SerializeField] private Renderer _plate;
        [Tooltip("The item's model is put under this.")]
        [SerializeField] private Transform _modelAnchor;
        [SerializeField] private Canvas _labelCanvas;
        [SerializeField] private Text _label;

        [Header("Motion")]
        [SerializeField, Min(0f)] private float _hoverHeight = 0.5f;
        [SerializeField, Min(0f)] private float _bobHeight = 0.07f;
        [SerializeField] private float _turnSpeed = 60f;
        [SerializeField, Min(0.01f)] private float _tossTime = 0.35f;
        [SerializeField, Min(0f)] private float _tossHeight = 0.8f;

        [Header("Glow")]
        [SerializeField] private Color _glowColor = new Color(0.75f, 0.78f, 0.85f);
        [SerializeField, Min(0f)] private float _glowStrength = 0.8f;
        [SerializeField, Min(0f)] private float _pulseSpeed = 3f;

        [Header("When E would take it")]
        [SerializeField, Min(1f)] private float _highlightScale = 1.35f;
        [SerializeField, Min(1f)] private float _highlightGlow = 2f;

        [Tooltip("Name colour for a weapon you already carry.")]
        [SerializeField] private Color _ownedColor = new Color(0.55f, 0.55f, 0.55f);
        [Tooltip("The name is hidden beyond this distance from the camera, in meters.")]
        [SerializeField, Min(1f)] private float _labelRange = 14f;

        private ItemPickup _pickup;
        private ItemDefinition _shown;
        private MaterialPropertyBlock _properties;
        private Transform _camera;
        private Vector3 _plateScale;
        private float _phase;
        private float _age;
        private float _scale = 1f;

        private void Awake()
        {
            _pickup = GetComponent<ItemPickup>();
            _properties = new MaterialPropertyBlock();
            _plateScale = _plate.transform.localScale;
            _phase = Random.value * 10f;
        }

        private void OnEnable()
        {
            _pickup.Changed += ShowModel;
        }

        private void OnDisable()
        {
            _pickup.Changed -= ShowModel;
        }

        private void Start()
        {
            Camera main = Camera.main;
            _camera = main != null ? main.transform : null;
        }

        private void ShowModel()
        {
            ItemDefinition item = _pickup.Item;
            if (item == null || item == _shown)
            {
                return;
            }

            _shown = item;
            if (item.Model != null)
            {
                Instantiate(item.Model, _modelAnchor);
            }
        }

        private void LateUpdate()
        {
            if (_shown == null)
            {
                return;
            }

            _age += Time.deltaTime;
            float time = Time.time + _phase;
            bool isHighlighted = _pickup.IsHighlighted;
            _scale = Mathf.MoveTowards(_scale, isHighlighted ? _highlightScale : 1f, Time.deltaTime * 4f);

            PlaceModel(time);
            Glow(time, isHighlighted);
            UpdateLabel(isHighlighted);
        }

        private void PlaceModel(float time)
        {
            Vector3 rest = transform.position + Vector3.up * (_hoverHeight + Mathf.Sin(time * 2f) * _bobHeight);
            float toss = Mathf.Clamp01(_age / _tossTime);
            Vector3 position = Vector3.Lerp(_pickup.TossedFrom, rest, toss) +
                Vector3.up * (Mathf.Sin(toss * Mathf.PI) * _tossHeight);

            _modelAnchor.SetPositionAndRotation(position, Quaternion.Euler(0f, time * _turnSpeed, 0f));
            _modelAnchor.localScale = Vector3.one * _scale;
        }

        private void Glow(float time, bool isHighlighted)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(time * _pulseSpeed);
            float strength = _glowStrength * pulse * (isHighlighted ? _highlightGlow : 1f);
            _properties.SetColor(EmissionColor, _glowColor * strength);
            _plate.SetPropertyBlock(_properties);
            _plate.transform.localScale = _plateScale * _scale;
        }

        private void UpdateLabel(bool isHighlighted)
        {
            if (_camera == null)
            {
                return;
            }

            bool isNear = (_camera.position - transform.position).sqrMagnitude <= _labelRange * _labelRange;
            _labelCanvas.enabled = isNear;
            if (!isNear)
            {
                return;
            }

            _labelCanvas.transform.rotation = _camera.rotation;

            string text = _pickup.Count > 1 ? $"{_shown.DisplayName} x{_pickup.Count}" : _shown.DisplayName;

            // Tells you why walking over it does nothing.
            PlayerInventory local = PlayerInventory.Local;
            if (!_shown.UsesHotbar && local != null && !local.HasRoom(_shown))
            {
                text += "  (full)";
            }

            bool isOwned = local != null && !_pickup.IsAvailableTo(local);
            if (isOwned)
            {
                text += "  (owned)";
            }

            if (_label.text != text)
            {
                _label.text = text;
            }

            Color color = isHighlighted ? Color.white : Color.Lerp(_shown.Color, Color.white, 0.35f);
            _label.color = isOwned ? _ownedColor : color;
        }
    }
}
