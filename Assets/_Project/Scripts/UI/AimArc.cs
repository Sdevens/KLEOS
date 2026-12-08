using System.Collections.Generic;
using SurvivalGame.Combat;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.UI
{
    /// <summary>
    /// While the local player is drawing the bow, shows the arrow's path from the bow towards
    /// where it would land. Near full draw the end of the path rises to meet the reticle, which
    /// rides it there, and the path then fades away.
    /// </summary>
    [DefaultExecutionOrder(999)] // After the camera has moved, and before the reticle reads it.
    public class AimArc : MonoBehaviour
    {
        [SerializeField] private LineRenderer _line;
        [SerializeField, Min(0.001f)] private float _startWidth = 0.015f;
        [SerializeField, Min(0.001f)] private float _endWidth = 0.06f;
        [Tooltip("Widens a distant end so it stays visible: meters of width per meter of distance.")]
        [SerializeField, Min(0f)] private float _farWidthPerMeter = 0.0015f;
        [SerializeField] private Color _color = new Color(1f, 1f, 1f, 0.85f);
        [Tooltip("Draw strength at which the end of the path starts rising to the reticle.")]
        [SerializeField, Range(0f, 0.95f)] private float _settleStart = 0.7f;
        [SerializeField, Min(0.01f)] private float _fadeInTime = 0.08f;
        [SerializeField, Min(0.01f)] private float _fadeOutTime = 0.18f;

        private readonly List<Vector3> _points = new List<Vector3>();

        private PlayerBow _bow;
        private Camera _camera;
        private float _alpha;

        /// <summary>0 early in the draw, rising to 1 as the path meets the reticle at full draw.</summary>
        public float Settle { get; private set; }

        /// <summary>Where the drawn path currently ends, in the world.</summary>
        public Vector3 End => _points.Count > 0 ? _points[_points.Count - 1] : Vector3.zero;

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

            // May already be gone if the whole scene is closing.
            if (_line != null)
            {
                _line.enabled = false;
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
            if (_bow.IsDrawing && (isShown || _alpha > 0f))
            {
                Settle = isShown ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_settleStart, 1f, _bow.Draw)) : 1f;
                UpdatePath();
            }

            _line.enabled = _alpha > 0f && _points.Count > 1;
            Color color = _color;
            color.a *= _alpha;
            _line.startColor = color;
            _line.endColor = color;
        }

        private void UpdatePath()
        {
            _bow.PredictPath(_points);

            // The point under the reticle, as far from the camera as the path's end.
            Vector3 eye = _camera.transform.position;
            float distance = Vector3.Distance(eye, End);
            Vector3 aimed = eye + _bow.GetCrosshairDirection() * distance;
            Vector3 rise = (aimed - End) * Settle;
            _line.startWidth = _startWidth;
            _line.endWidth = Mathf.Max(_endWidth, distance * _farWidthPerMeter);

            // Bend the whole path, so it stays attached to the bow and its end meets the reticle.
            _line.positionCount = _points.Count;
            for (int i = 0; i < _points.Count; i++)
            {
                // Squared, the same shape as gravity's pull, so the path never bulges.
                float along = (float)i / (_points.Count - 1);
                _points[i] += rise * (along * along);
                _line.SetPosition(i, _points[i]);
            }
        }
    }
}
