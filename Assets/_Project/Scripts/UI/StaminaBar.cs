using SurvivalGame.Player;
using SurvivalGame.SurvivalStats;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// A thin bar for the local player's stamina. It fades away while nothing is changing, comes
    /// back quickly when stamina drains or refills, and flashes white when it runs out.
    /// </summary>
    public class StaminaBar : MonoBehaviour
    {
        [Tooltip("The visible bar. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private GameObject _bar;
        [Tooltip("Fades the whole bar.")]
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _background;
        [SerializeField] private Image _fill;
        [SerializeField] private Color _normalColor = new Color(0.95f, 0.8f, 0.25f);
        [Tooltip("Shown after stamina hits zero, until sprinting is possible again.")]
        [SerializeField] private Color _exhaustedColor = new Color(0.9f, 0.3f, 0.25f);

        [Header("Fading (seconds)")]
        [SerializeField, Min(0.01f)] private float _fadeInTime = 0.08f;
        [SerializeField, Min(0.01f)] private float _fadeOutTime = 0.5f;
        [Tooltip("How long the bar stays after the last change. Longer than the pause before stamina refills.")]
        [SerializeField, Min(0f)] private float _holdTime = 0.9f;

        [Header("Running out")]
        [SerializeField, Min(0.01f)] private float _flashTime = 0.6f;
        [SerializeField, Min(1)] private int _flashCount = 2;

        private Stamina _stamina;
        private Color _backgroundColor;
        private float _lastValue;
        private float _lastChangeTime;
        private float _flashTimer;

        private void Awake()
        {
            _backgroundColor = _background.color;
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void Start()
        {
            _bar.SetActive(_stamina != null);
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;

            if (_stamina != null)
            {
                _stamina.Changed -= Refresh;
            }
        }

        private void Attach(LocalPlayer player)
        {
            _stamina = player.Stamina;
            _stamina.Changed += Refresh;
            _bar.SetActive(true);

            // Starts hidden: appearing is not a change.
            _lastValue = _stamina.Normalized;
            _lastChangeTime = float.NegativeInfinity;
            _flashTimer = 0f;
            _group.alpha = 0f;
            _fill.rectTransform.anchorMax = new Vector2(_lastValue, 1f);
        }

        private void Detach()
        {
            _stamina.Changed -= Refresh;
            _stamina = null;

            // The bar may already be gone if the whole scene is closing.
            if (_bar != null)
            {
                _bar.SetActive(false);
            }
        }

        private void Refresh()
        {
            float value = _stamina.Normalized;
            _fill.rectTransform.anchorMax = new Vector2(value, 1f);

            if (Mathf.Approximately(value, _lastValue))
            {
                return;
            }

            if (value <= 0f && _lastValue > 0f)
            {
                _flashTimer = _flashTime;
            }

            _lastValue = value;
            _lastChangeTime = Time.time;
        }

        private void Update()
        {
            if (_stamina == null)
            {
                return;
            }

            bool isVisible = _flashTimer > 0f || Time.time - _lastChangeTime < _holdTime;
            float fadeTime = isVisible ? _fadeInTime : _fadeOutTime;
            _group.alpha = Mathf.MoveTowards(_group.alpha, isVisible ? 1f : 0f, Time.deltaTime / fadeTime);

            // An empty bar has no fill left to color, so the background flashes too.
            float flash = 0f;
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                float progress = 1f - Mathf.Clamp01(_flashTimer / _flashTime);
                flash = Mathf.Abs(Mathf.Sin(progress * _flashCount * Mathf.PI));
            }

            _background.color = Color.Lerp(_backgroundColor, Color.white, flash);
            _fill.color = Color.Lerp(_stamina.IsExhausted ? _exhaustedColor : _normalColor, Color.white, flash);
        }
    }
}
