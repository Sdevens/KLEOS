using SurvivalGame.Effects;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// A soft, tall column of the god's colour over a usable challenge prop, with a few slow motes, so a quest place can be
    /// spotted over roofs and trees from a good way off. Visible within <see cref="SeenWithin"/> meters and only while
    /// the prop can be used. Looks only, runs on every computer.
    /// </summary>
    public class ChallengeBeacon : MonoBehaviour
    {
        private ChallengeProp _prop;
        private GameObject _column;
        private Color _color;
        private float _height = 16f;
        private float _nextMote;

        /// <summary>How far away the column can be seen, in meters.</summary>
        public float SeenWithin { get; set; } = 150f;

        public void Init(ChallengeProp prop, Color color, float height)
        {
            _prop = prop;
            _color = color;
            _height = height;
        }

        /// <summary>Makes the column taller (the hidden obol uses a tall one to show over the city roofs).</summary>
        public void SetHeight(float height)
        {
            _height = height;
            if (_column != null)
            {
                Destroy(_column);
                _column = null;
            }
        }

        private void Update()
        {
            Camera eye = SurvivalGame.World.ViewCamera.Current;
            bool show = eye != null && _prop != null && _prop.CanInteract &&
                        (eye.transform.position - transform.position).sqrMagnitude < SeenWithin * SeenWithin;
            if (!show)
            {
                if (_column != null && _column.activeSelf)
                {
                    _column.SetActive(false);
                }

                return;
            }

            if (_column == null)
            {
                Color soft = new Color(_color.r, _color.g, _color.b, 0.16f);
                _column = ChallengeKit.Shape(transform, PrimitiveType.Cylinder, soft, transform.position + Vector3.up * _height * 0.5f,
                    new Vector3(0.7f, _height * 0.5f, 0.7f), 0f, false, true);
                _column.name = "Quest Beacon";
            }

            if (!_column.activeSelf)
            {
                _column.SetActive(true);
            }

            // A slow breathing in width so it reads as a light and not as a pole.
            float width = 0.7f + 0.12f * Mathf.Sin(Time.time * 1.6f + transform.position.x);
            Vector3 scale = _column.transform.localScale;
            _column.transform.localScale = new Vector3(width / transform.lossyScale.x, scale.y, width / transform.lossyScale.z);

            if (Time.time >= _nextMote)
            {
                _nextMote = Time.time + 0.5f;
                Fx.Motes(transform.position + Vector3.up * 0.3f, 1, _color, 0.8f, 2.2f, 4f);
            }
        }
    }
}
