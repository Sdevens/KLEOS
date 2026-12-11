using SurvivalGame.Combat;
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

        [Tooltip("The name is hidden beyond this distance from the camera, in meters.")]
        [SerializeField, Min(1f)] private float _labelRange = 14f;
        [Tooltip("The name's on-screen letter height never grows past this up close, in pixels at 1080p.")]
        [SerializeField, Min(1f)] private float _labelMaxPixels = 26f;
        [Tooltip("The name's on-screen letter height never shrinks below this far away, in pixels at 1080p.")]
        [SerializeField, Min(1f)] private float _labelMinPixels = 16f;
        [Tooltip("The name of the item E would take is drawn this much larger.")]
        [SerializeField, Min(1f)] private float _labelHighlightScale = 1.15f;

        private ItemPickup _pickup;
        private ItemDefinition _shown;
        private MaterialPropertyBlock _properties;
        private Transform _camera;
        private Camera _cameraLens;
        private Vector3 _labelScale;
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
            _labelScale = _labelCanvas.transform.localScale;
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
            // The name label is hidden behind walls.
            SurvivalGame.UI.WorldLabel.Attach(_labelCanvas.gameObject, transform.root);

            Camera main = Camera.main;
            _camera = main != null ? main.transform : null;
            _cameraLens = main;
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
            else
            {
                // Gray-box items have no prefab: build them from their shape data.
                Transform model = WeaponModelBuilder.BuildItem(item, _modelAnchor);
                if (model != null)
                {
                    if (item.Type == ItemType.Weapon)
                    {
                        // Lie the weapon on its side, centred, like a pickup.
                        float length = item.MeleeWeapon != null ? item.MeleeWeapon.BladeLength : 1f;
                        model.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                        model.localPosition = Vector3.up * (-length * 0.5f * 0.6f);
                        model.localScale = Vector3.one * 0.6f;
                    }
                    else
                    {
                        model.localScale = Vector3.one * 0.35f;
                        model.localPosition = new Vector3(0f, -item.WornShapeCenterY() * 0.35f, 0f);
                    }
                }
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

        /// <summary>
        /// How much to grow or shrink the name so its letters stay between <see cref="_labelMinPixels"/> and
        /// <see cref="_labelMaxPixels"/> tall on screen (1080p): a fixed world size filled the screen up close.
        /// </summary>
        private float LabelSizeFactor(float distance, bool isHighlighted)
        {
            float pixels = NaturalLabelPixels(distance);
            float wanted = Mathf.Clamp(pixels, _labelMinPixels, _labelMaxPixels);
            float factor = pixels > 0.001f ? wanted / pixels : 1f;
            return factor * (isHighlighted ? _labelHighlightScale : 1f);
        }

        // How tall the name's letters would be on screen (pixels at 1080p) at its unscaled world size.
        private float NaturalLabelPixels(float distance)
        {
            float fieldOfView = _cameraLens != null ? _cameraLens.fieldOfView : 60f;
            Vector3 scale = _labelScale == Vector3.zero ? _labelCanvas.transform.localScale : _labelScale;
            float worldHeight = _label.fontSize * scale.y;
            float viewHeight = 2f * Mathf.Max(distance, 0.05f) * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            return worldHeight / viewHeight * 1080f;
        }

        /// <summary>For tests: the name's letter height on screen (pixels at 1080p) seen from this far away.</summary>
        public float LabelPixelsAt(float distance, bool isHighlighted = false)
        {
            return NaturalLabelPixels(distance) * LabelSizeFactor(distance, isHighlighted);
        }

        /// <summary>For tests: the smallest and largest letter height the name may have on screen (1080p).</summary>
        public Vector2 LabelPixelLimits => new Vector2(_labelMinPixels, _labelMaxPixels * _labelHighlightScale);

        private void UpdateLabel(bool isHighlighted)
        {
            if (_camera == null)
            {
                return;
            }

            float distance = Vector3.Distance(_camera.position, _labelCanvas.transform.position);
            bool isNear = distance <= _labelRange;
            _labelCanvas.enabled = isNear;
            if (!isNear)
            {
                return;
            }

            _labelCanvas.transform.rotation = _camera.rotation;
            _labelCanvas.transform.localScale = _labelScale * LabelSizeFactor(distance, isHighlighted);

            string text = _pickup.Count > 1 ? $"{_shown.DisplayName} x{_pickup.Count}" : _shown.DisplayName;

            if (_label.text != text)
            {
                _label.text = text;
            }

            Color color = isHighlighted ? Color.white : Color.Lerp(_shown.Color, Color.white, 0.35f);
            _label.color = color;
        }
    }
}
