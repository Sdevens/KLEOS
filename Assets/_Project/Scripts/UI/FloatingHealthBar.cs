using SurvivalGame.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The small health bar above other players and mobs. Hidden over your own head and over
    /// the dead.
    /// </summary>
    public class FloatingHealthBar : MonoBehaviour
    {
        [SerializeField] private Health _health;
        [SerializeField] private Canvas _canvas;
        [SerializeField] private Image _fill;

        private Transform _camera;

        private void Start()
        {
            _camera = Camera.main.transform;
        }

        private void LateUpdate()
        {
            // "Local player" rather than "owner": the host also owns every mob.
            bool isVisible = _camera != null && _health.IsSpawned && !_health.IsLocalPlayer && !_health.IsDead;
            _canvas.enabled = isVisible;

            if (isVisible)
            {
                // Always face the camera so the bar is readable.
                transform.rotation = _camera.rotation;
                _fill.rectTransform.anchorMax = new Vector2(_health.Normalized, 1f);
            }
        }
    }
}
