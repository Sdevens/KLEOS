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

        private Transform _camera;
        private float _age;

        public void Show(float damage)
        {
            _text.text = Mathf.RoundToInt(damage).ToString();
        }

        private void Awake()
        {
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
