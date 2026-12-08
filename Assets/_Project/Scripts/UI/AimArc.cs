using System.Collections.Generic;
using SurvivalGame.Combat;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.UI
{
    /// <summary>
    /// While the local player is drawing the bow, shows the arrow's path from the bow to where it
    /// would land at the current draw. Fades away at full draw, when the reticle takes over.
    /// </summary>
    [DefaultExecutionOrder(1000)] // After the camera has moved.
    public class AimArc : MonoBehaviour
    {
        [SerializeField] private LineRenderer _line;
        [Tooltip("A dot on screen marking the landing point.")]
        [SerializeField] private RectTransform _landingMarker;
        [SerializeField] private CanvasGroup _landingGroup;
        [SerializeField] private Color _color = new Color(1f, 1f, 1f, 0.85f);
        [SerializeField, Min(0.01f)] private float _fadeInTime = 0.08f;
        [SerializeField, Min(0.01f)] private float _fadeOutTime = 0.18f;

        private readonly List<Vector3> _points = new List<Vector3>();

        private PlayerBow _bow;
        private Camera _camera;
        private float _alpha;

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
            Hide();
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
        }

        private void Attach(LocalPlayer player)
        {
            _bow = player.Bow;
            _camera = Camera.main;
        }

        private void Detach()
        {
            _bow = null;
            Hide();
        }

        private void Hide()
        {
            _alpha = 0f;
            _points.Clear();

            // Either may already be gone if the whole scene is closing.
            if (_line != null)
            {
                _line.enabled = false;
            }

            if (_landingGroup != null)
            {
                _landingGroup.alpha = 0f;
            }
        }

        private void LateUpdate()
        {
            if (_bow == null)
            {
                return;
            }

            bool isShown = _bow.IsBuildingDraw;
            _alpha = Mathf.MoveTowards(_alpha, isShown ? 1f : 0f,
                Time.deltaTime / (isShown ? _fadeInTime : _fadeOutTime));

            // While fading out after a shot, the last path stays where it was.
            if (_bow.IsDrawing && _alpha > 0f)
            {
                _bow.PredictPath(_points);
                _line.positionCount = _points.Count;
                for (int i = 0; i < _points.Count; i++)
                {
                    _line.SetPosition(i, _points[i]);
                }
            }

            _line.enabled = _alpha > 0f && _points.Count > 1;
            Color color = _color;
            color.a *= _alpha;
            _line.startColor = color;
            _line.endColor = color;
            PlaceLandingMarker();
        }

        private void PlaceLandingMarker()
        {
            if (_points.Count < 2)
            {
                _landingGroup.alpha = 0f;
                return;
            }

            Vector3 screen = _camera.WorldToScreenPoint(_points[_points.Count - 1]);
            _landingGroup.alpha = screen.z > 0f ? _alpha : 0f;
            _landingMarker.position = new Vector3(screen.x, screen.y, 0f);
        }
    }
}
