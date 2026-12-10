using UnityEngine;

namespace SurvivalGame.UI
{
    /// <summary>
    /// Makes floating text in the world respect line of sight: signs, bot labels, health bars, pickup names.
    /// A few times a second it checks for a clear line from the camera; when a wall or the ground is in the way the
    /// label fades out. Text drawn with a TextMesh also gets a depth-tested material (Unity's own text shader draws
    /// through walls), so even the edge of a wall cuts it off correctly. Add it to the label's own object.
    /// </summary>
    public class WorldLabel : MonoBehaviour
    {
        private const float CheckEvery = 0.12f;
        private const float FadeSeconds = 0.15f;

        [Tooltip("Colliders under this object never block the label (its owner: the stall, the bot). Defaults to the parent.")]
        [SerializeField] private Transform _ignoreUnder;

        private static Material _worldTextMaterial;
        private static int _blockingMask = -1;

        private CanvasGroup _group;
        private Renderer _renderer;
        private float _nextCheck;
        private bool _isClear = true;
        private float _alpha = 1f;
        private Camera _camera;
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        /// <summary>
        /// Labels under this object are hidden (set by the merchant screen to the stall being traded at, so its big
        /// sign never shows behind the window).
        /// </summary>
        public static Transform Suppressed { get; set; }

        /// <summary>True while the camera has a clear view of the label.</summary>
        public bool IsClear => _isClear;

        /// <summary>Adds the component unless it is already there.</summary>
        public static WorldLabel Attach(GameObject target, Transform ignoreUnder = null)
        {
            WorldLabel label = target.GetComponent<WorldLabel>();
            if (label == null)
            {
                label = target.AddComponent<WorldLabel>();
            }

            if (ignoreUnder != null)
            {
                label._ignoreUnder = ignoreUnder;
            }

            return label;
        }

        private void Awake()
        {
            if (_ignoreUnder == null)
            {
                _ignoreUnder = transform.parent != null ? transform.parent : transform;
            }

            if (_blockingMask < 0)
            {
                // Everything solid except characters (a body in front of a sign does not hide it), UI and the
                // Ignore Raycast layer.
                _blockingMask = Physics.DefaultRaycastLayers & ~LayerMask.GetMask("Character", "UI", "Ignore Raycast");
            }

            TextMesh text = GetComponent<TextMesh>();
            if (text != null)
            {
                _renderer = GetComponent<MeshRenderer>();
                UseDepthTestedText(text, _renderer);
            }
            else
            {
                _group = GetComponent<CanvasGroup>();
                if (_group == null)
                {
                    _group = gameObject.AddComponent<CanvasGroup>();
                }

                _group.interactable = false;
                _group.blocksRaycasts = false;
            }

            // Spread the checks of many labels over different frames.
            _nextCheck = Time.time + Random.value * CheckEvery;
        }

        private static void UseDepthTestedText(TextMesh text, Renderer renderer)
        {
            if (renderer == null || text.font == null)
            {
                return;
            }

            if (_worldTextMaterial == null)
            {
                Shader shader = Shader.Find("KLEOS/World Text");
                if (shader == null)
                {
                    return;
                }

                _worldTextMaterial = new Material(shader) { name = "World Text" };
            }

            // One material per font (the font's texture); all signs share the legacy font.
            if (_worldTextMaterial.mainTexture != text.font.material.mainTexture)
            {
                _worldTextMaterial.mainTexture = text.font.material.mainTexture;
            }

            renderer.sharedMaterial = _worldTextMaterial;
        }

        private void LateUpdate()
        {
            if (Time.time >= _nextCheck)
            {
                _nextCheck = Time.time + CheckEvery;
                _isClear = CheckLineOfSight();
            }

            bool shown = _isClear && (Suppressed == null || !transform.IsChildOf(Suppressed));
            _alpha = Mathf.MoveTowards(_alpha, shown ? 1f : 0f, Time.deltaTime / FadeSeconds);
            if (_group != null)
            {
                _group.alpha = _alpha;
            }
            else if (_renderer != null)
            {
                _renderer.enabled = _alpha > 0.01f;
            }
        }

        private bool CheckLineOfSight()
        {
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
                if (_camera == null)
                {
                    return true;
                }
            }

            Vector3 from = _camera.transform.position;
            Vector3 to = transform.position;
            Vector3 line = to - from;
            float distance = line.magnitude;
            if (distance < 0.05f)
            {
                return true;
            }

            int count = Physics.RaycastNonAlloc(from, line / distance, _hits, distance - 0.05f, _blockingMask,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!_hits[i].collider.transform.IsChildOf(_ignoreUnder))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
