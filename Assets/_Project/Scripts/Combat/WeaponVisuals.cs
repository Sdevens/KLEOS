using SurvivalGame.Inventory;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Shows the weapon a player is holding and animates the bow: it tilts with their aim and
    /// the string and arrow pull back as they draw. Looks only.
    /// </summary>
    [RequireComponent(typeof(PlayerWeapons))]
    [RequireComponent(typeof(PlayerBow))]
    [RequireComponent(typeof(PlayerController))]
    public class WeaponVisuals : MonoBehaviour
    {
        [SerializeField] private GameObject _sword;
        [SerializeField] private Transform _bow;
        [SerializeField] private Transform _upperString;
        [SerializeField] private Transform _lowerString;
        [SerializeField] private GameObject _nockedArrow;

        [Header("Bow shape (meters, relative to the grip)")]
        [Tooltip("Where the string joins the top of the bow. The bottom mirrors it.")]
        [SerializeField] private Vector3 _stringTip = new Vector3(0f, 0.62f, -0.2f);
        [Tooltip("How far the string moves back at full draw.")]
        [SerializeField, Min(0f)] private float _pullDistance = 0.35f;
        [SerializeField, Min(0f)] private float _arrowLength = 0.8f;
        [Tooltip("Where the grip is held, relative to the feet when standing.")]
        [SerializeField] private Vector3 _holdPosition = new Vector3(0.65f, 1.15f, 0.45f);

        private PlayerWeapons _weapons;
        private PlayerBow _playerBow;
        private PlayerController _controller;

        private void Awake()
        {
            _weapons = GetComponent<PlayerWeapons>();
            _playerBow = GetComponent<PlayerBow>();
            _controller = GetComponent<PlayerController>();
        }

        private void LateUpdate()
        {
            bool holdsBow = _weapons.Current == WeaponType.Bow;
            _sword.SetActive(!holdsBow);
            _bow.gameObject.SetActive(holdsBow);
            if (!holdsBow)
            {
                return;
            }

            Vector3 position = _holdPosition;
            position.y *= _controller.HeightFraction;
            _bow.SetLocalPositionAndRotation(position, Quaternion.Euler(_playerBow.AimPitch, 0f, 0f));

            Vector3 nock = new Vector3(0f, 0f, _stringTip.z - _pullDistance * _playerBow.Draw);
            Vector3 lowerTip = new Vector3(_stringTip.x, -_stringTip.y, _stringTip.z);
            Stretch(_upperString, _stringTip, nock);
            Stretch(_lowerString, lowerTip, nock);

            _nockedArrow.SetActive(_playerBow.IsDrawing);
            _nockedArrow.transform.localPosition = nock + Vector3.forward * _arrowLength;
        }

        // Places a thin cube so that it joins two points.
        private static void Stretch(Transform cube, Vector3 from, Vector3 to)
        {
            Vector3 offset = to - from;
            cube.SetLocalPositionAndRotation(from + offset * 0.5f, Quaternion.LookRotation(offset));
            Vector3 scale = cube.localScale;
            scale.z = offset.magnitude;
            cube.localScale = scale;
        }
    }
}
