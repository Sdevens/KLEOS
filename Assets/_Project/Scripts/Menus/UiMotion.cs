using UnityEngine;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// Subtle entrance for a window or panel (ART_DIRECTION.md: things ease in and out, nothing snaps except danger
    /// warnings): each time it is shown it fades in and settles from a slightly smaller scale. Real time, so it also
    /// plays in a paused solo game.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class UiMotion : MonoBehaviour
    {
        [Tooltip("Seconds to ease in.")]
        [SerializeField] private float _duration = 0.16f;

        [Tooltip("Scale it starts from.")]
        [SerializeField] private float _fromScale = 0.965f;

        private CanvasGroup _group;
        private float _started;
        private bool _playing;

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            if (_group == null)
            {
                _group = gameObject.AddComponent<CanvasGroup>();
            }
        }

        private void OnEnable()
        {
            _started = Time.unscaledTime;
            _playing = true;
            Apply(0f);
        }

        private void OnDisable()
        {
            Apply(1f);
            _playing = false;
        }

        private void Update()
        {
            if (!_playing)
            {
                return;
            }

            float t = Mathf.Clamp01((Time.unscaledTime - _started) / Mathf.Max(0.01f, _duration));
            Apply(t);
            _playing = t < 1f;
        }

        private void Apply(float t)
        {
            // Ease out (fast start, gentle end).
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            if (_group != null)
            {
                _group.alpha = Mathf.Lerp(0f, 1f, eased);
            }

            transform.localScale = Vector3.one * Mathf.Lerp(_fromScale, 1f, eased);
        }
    }
}
