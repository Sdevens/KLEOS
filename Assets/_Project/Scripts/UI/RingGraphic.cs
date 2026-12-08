using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// Draws a circle on screen. When the line is as thick as the circle's size it is a solid dot.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class RingGraphic : MaskableGraphic
    {
        [SerializeField, Min(0f)] private float _radius = 2.5f;
        [SerializeField, Min(0f)] private float _thickness = 2.5f;
        [SerializeField, Range(8, 96)] private int _segments = 48;

        public void SetShape(float radius, float thickness)
        {
            if (!Mathf.Approximately(radius, _radius) || !Mathf.Approximately(thickness, _thickness))
            {
                _radius = radius;
                _thickness = thickness;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float inner = Mathf.Max(0f, _radius - _thickness);

            for (int i = 0; i <= _segments; i++)
            {
                float angle = i * Mathf.PI * 2f / _segments;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(direction * _radius, color, Vector2.zero);
                mesh.AddVert(direction * inner, color, Vector2.zero);
            }

            for (int i = 0; i < _segments; i++)
            {
                int first = i * 2;
                mesh.AddTriangle(first, first + 2, first + 1);
                mesh.AddTriangle(first + 1, first + 2, first + 3);
            }
        }
    }
}
