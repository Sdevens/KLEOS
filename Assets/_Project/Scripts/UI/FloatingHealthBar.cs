using SurvivalGame.Combat;
using SurvivalGame.Player;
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

        [Tooltip("For players: how far above the top of the head the bar floats, in meters.")]
        [SerializeField, Min(0f)] private float _headLift = 0.55f;

        private Transform _camera;
        private PlayerController _player;

        private void Start()
        {
            _camera = Camera.main.transform;
            _player = GetComponentInParent<PlayerController>();

            // Hidden behind walls; the body it floats over never hides it.
            WorldLabel.Attach(_canvas.gameObject, _health != null ? _health.transform : transform.root);
        }

        private void LateUpdate()
        {
            // "Local player" rather than "owner": the host also owns every mob.
            bool isVisible = _camera != null && _health.IsSpawned && !_health.IsLocalPlayer && !_health.IsDead &&
                SurvivalGame.Menus.GameSettings.ShowHealthBars;
            _canvas.enabled = isVisible;

            if (isVisible)
            {
                // Always face the camera so the bar is readable.
                transform.rotation = Quaternion.LookRotation(transform.position - _camera.position, _camera.up);

                // A player's bar sits just over the head, whatever the body height.
                if (_player != null)
                {
                    transform.position = _player.transform.position + Vector3.up * (_player.Height + _headLift);
                }

                _fill.rectTransform.anchorMax = new Vector2(_health.Normalized, 1f);
            }
        }
    }
}
