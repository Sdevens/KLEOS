using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// The bow's crosshair. It drifts with aim sway, opens up when unsteady, shows how far the
    /// string is drawn and flashes a marker when an arrow hits someone.
    /// </summary>
    [DefaultExecutionOrder(1000)] // After the camera has moved.
    public class Crosshair : MonoBehaviour
    {
        [Tooltip("The visible crosshair. Must be a child object, so this script stays active while it is hidden.")]
        [SerializeField] private RectTransform _root;
        [Tooltip("Four marks, in the order up, down, left, right.")]
        [SerializeField] private Image[] _marks;
        [SerializeField] private GameObject _drawBar;
        [SerializeField] private Image _drawFill;
        [SerializeField] private GameObject _hitMarker;
        [SerializeField] private Image[] _hitMarks;

        [Header("Feel")]
        [Tooltip("Gap between the middle and each mark when perfectly steady, in screen units.")]
        [SerializeField, Min(0f)] private float _baseGap = 7f;
        [Tooltip("Extra gap for each degree of unsteadiness.")]
        [SerializeField, Min(0f)] private float _gapPerDegree = 6f;
        [SerializeField, Min(0f)] private float _hitMarkerTime = 0.2f;
        [SerializeField] private Color _normalColor = Color.white;
        [SerializeField] private Color _fullDrawColor = new Color(1f, 0.85f, 0.2f);
        [SerializeField] private Color _tiredColor = new Color(1f, 0.35f, 0.3f);
        [SerializeField] private Color _headshotColor = new Color(1f, 0.25f, 0.2f);

        private PlayerBow _bow;
        private PlayerWeapons _weapons;
        private Health _health;
        private AimSway _sway;
        private Camera _camera;
        private float _hitTimer;

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void Start()
        {
            _root.gameObject.SetActive(false);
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
            _weapons = player.Weapons;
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
            bool isVisible = _bow != null && _weapons.Current == WeaponType.Bow && !_health.IsDead;
            _root.gameObject.SetActive(isVisible);
            if (!isVisible)
            {
                return;
            }

            Vector3 aimed = _camera.transform.position + _bow.GetCrosshairDirection() * 10f;
            Vector3 screen = _camera.WorldToScreenPoint(aimed);
            _root.position = new Vector3(screen.x, screen.y, 0f);

            UpdateMarks();

            _drawBar.SetActive(_bow.IsDrawing);
            _drawFill.rectTransform.anchorMax = new Vector2(_bow.Draw, 1f);

            _hitTimer -= Time.deltaTime;
            _hitMarker.SetActive(_hitTimer > 0f);
        }

        private void UpdateMarks()
        {
            float gap = _baseGap + _sway.Amount * _gapPerDegree;
            _marks[0].rectTransform.anchoredPosition = Vector2.up * gap;
            _marks[1].rectTransform.anchoredPosition = Vector2.down * gap;
            _marks[2].rectTransform.anchoredPosition = Vector2.left * gap;
            _marks[3].rectTransform.anchoredPosition = Vector2.right * gap;

            Color color = _bow.IsTired ? _tiredColor : _bow.Draw >= 1f ? _fullDrawColor : _normalColor;
            foreach (Image mark in _marks)
            {
                mark.color = color;
            }

            _drawFill.color = color;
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
