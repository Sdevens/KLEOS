using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The reticle: a white dot while holding any weapon. With the bow it opens into a circle
    /// showing how far arrows may stray and trails the body's momentum. It is hidden when a draw
    /// starts, then fades in at the end of the aiming arc and rides it up into place.
    /// Also flashes a marker when an arrow hits someone.
    /// </summary>
    [DefaultExecutionOrder(1000)] // After the camera has moved.
    public class Crosshair : MonoBehaviour
    {
        [Tooltip("The visible crosshair. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private RectTransform _root;
        [SerializeField] private RingGraphic _reticle;
        [SerializeField] private CanvasGroup _reticleGroup;
        [SerializeField] private AimArc _arc;
        [SerializeField] private GameObject _hitMarker;
        [SerializeField] private Image[] _hitMarks;

        [Header("Reticle (screen units)")]
        [SerializeField, Min(0.5f)] private float _dotRadius = 2.5f;
        [SerializeField, Min(0.5f)] private float _lineWidth = 1.8f;
        [SerializeField, Min(0.01f)] private float _fadeTime = 0.12f;

        [Header("Colors")]
        [SerializeField] private Color _normalColor = Color.white;
        [SerializeField] private Color _tiredColor = new Color(1f, 0.35f, 0.3f);
        [SerializeField] private Color _headshotColor = new Color(1f, 0.25f, 0.2f);
        [SerializeField, Min(0f)] private float _hitMarkerTime = 0.2f;

        private PlayerBow _bow;
        private PlayerHotbar _hotbar;
        private Health _health;
        private AimSway _sway;
        private Camera _camera;
        private Canvas _canvas;
        private float _hitTimer;

        private void Awake()
        {
            _canvas = GetComponentInParent<Canvas>();
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void Start()
        {
            _root.gameObject.SetActive(_bow != null);
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
            Detach();
        }

        private void Attach(LocalPlayer player)
        {
            _bow = player.Bow;
            _hotbar = player.Hotbar;
            _health = player.Health;
            _sway = player.Sway;
            _camera = Camera.main;
            _hitTimer = 0f;
            _bow.ArrowHit += ShowHitMarker;
        }

        private void Detach()
        {
            if (_bow != null)
            {
                _bow.ArrowHit -= ShowHitMarker;
                _bow = null;
            }

            // May already be gone if the whole scene is closing.
            if (_root != null)
            {
                _root.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            bool isVisible = _bow != null && !_health.IsDead && SurvivalGame.Menus.GameSettings.ShowCrosshair &&
                !SurvivalGame.Economy.MerchantUi.IsShown;
            _root.gameObject.SetActive(isVisible);
            if (!isVisible)
            {
                return;
            }

            if (_hotbar.Current == WeaponType.Bow)
            {
                UpdateForBow();
            }
            else
            {
                // A plain dot in the middle of the screen.
                _root.position = new Vector3(_camera.pixelWidth * 0.5f, _camera.pixelHeight * 0.5f, 0f);
                _reticle.SetShape(_dotRadius, _dotRadius);
                _reticle.color = _normalColor;
                _reticleGroup.alpha = 1f;
            }

            _hitTimer -= Time.deltaTime;
            _hitMarker.SetActive(_hitTimer > 0f);
        }

        private void UpdateForBow()
        {
            Vector3 aimed = _camera.transform.position + _bow.GetCrosshairDirection() * 10f;
            Vector3 screen = _camera.WorldToScreenPoint(aimed);

            // While the draw builds, sit on the end of the arc as it rises into place.
            bool isBuilding = _bow.IsBuildingDraw;
            if (isBuilding)
            {
                Vector3 end = _camera.WorldToScreenPoint(_arc.End);
                if (end.z > 0f)
                {
                    screen = end;
                }
            }

            _root.position = new Vector3(screen.x, screen.y, 0f);

            // The circle is exactly the area arrows can land in, at any zoom.
            float spread = Mathf.Tan(_sway.Bloom * Mathf.Deg2Rad) /
                Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) *
                (_camera.pixelHeight * 0.5f) / _canvas.scaleFactor;
            float radius = _dotRadius + spread;

            // Thins from a solid dot into a ring with a hole as it opens.
            _reticle.SetShape(radius, Mathf.Lerp(radius, _lineWidth, spread / 3f));
            _reticle.color = _bow.IsTired ? _tiredColor : _normalColor;

            // Gone the moment a draw starts; otherwise it returns smoothly, for example after an
            // early release.
            _reticleGroup.alpha = isBuilding
                ? _arc.Settle
                : Mathf.MoveTowards(_reticleGroup.alpha, 1f, Time.deltaTime / _fadeTime);
        }

        private void ShowHitMarker(HitOutcome outcome, Vector3 position, bool isHeadshot)
        {
            _hitTimer = _hitMarkerTime;
            foreach (Image mark in _hitMarks)
            {
                mark.color = isHeadshot ? _headshotColor : _normalColor;
            }
        }
    }
}
