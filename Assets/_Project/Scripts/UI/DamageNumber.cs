using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// A number that floats up, fades and removes itself.
    /// </summary>
    public class DamageNumber : MonoBehaviour
    {
        [SerializeField] private Text _text;
        [SerializeField, Min(0.1f)] private float _lifetime = 0.9f;
        [SerializeField] private float _riseSpeed = 1.2f;
        [Tooltip("Numbers further away than this grow so they stay readable, in meters.")]
        [SerializeField, Min(1f)] private float _fullSizeDistance = 10f;
        [SerializeField] private Color _headshotColor = new Color(1f, 0.3f, 0.15f);

        private Transform _camera;
        private float _age;

        public void Show(float damage, bool isHeadshot = false)
        {
            if (_camera == null)
            {
                return;
            }

            _text.text = Mathf.RoundToInt(damage).ToString();

            float size = Mathf.Max(1f, Vector3.Distance(_camera.position, transform.position) / _fullSizeDistance);
            if (isHeadshot)
            {
                _text.text += "!";
                _text.color = _headshotColor;
                size *= 1.3f;
            }

            transform.localScale *= size;
        }

        private void Awake()
        {
            if (!SurvivalGame.Menus.GameSettings.ShowDamageNumbers)
            {
                Destroy(gameObject);
                return;
            }

            _camera = Camera.main.transform;
        }

        private void LateUpdate()
        {
            _age += Time.deltaTime;
            if (_age >= _lifetime || _camera == null)
            {
                Destroy(gameObject);
                return;
            }

            transform.SetPositionAndRotation(
                transform.position + Vector3.up * (_riseSpeed * Time.deltaTime), _camera.rotation);

            Color color = _text.color;
            color.a = 1f - _age / _lifetime;
            _text.color = color;
        }
    }
}
