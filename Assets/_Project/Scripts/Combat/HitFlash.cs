using UnityEngine;

namespace SurvivalGame.Combat
{
    /// <summary>
    /// Briefly changes a character's color when a blade touches it.
    /// </summary>
    public class HitFlash : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private Renderer _renderer;
        [SerializeField, Min(0f)] private float _duration = 0.12f;
        [SerializeField, ColorUsage(false, true)] private Color _hitColor = new Color(4f, 4f, 4f);
        [SerializeField, ColorUsage(false, true)] private Color _blockedColor = new Color(0.3f, 0.6f, 3f);
        [SerializeField, ColorUsage(false, true)] private Color _parriedColor = new Color(4f, 3f, 0.3f);

        private MaterialPropertyBlock _block;
        private float _timer;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
        }

        public void Flash(HitOutcome outcome)
        {
            Color color = outcome switch
            {
                HitOutcome.Blocked => _blockedColor,
                HitOutcome.Parried => _parriedColor,
                _ => _hitColor,
            };

            _block.SetColor(BaseColor, color);
            _renderer.SetPropertyBlock(_block);
            _timer = _duration;
        }

        private void Update()
        {
            if (_timer <= 0f)
            {
                return;
            }

            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                // Removing the override brings the character's own color back.
                _renderer.SetPropertyBlock(null);
            }
        }
    }
}
