using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// Draws a piece of a ring on screen: between two radii and two compass angles (degrees from north, turning
    /// clockwise, the way the island's sections are counted). A full circle with inner radius 0 is a disc.
    /// Used by the full map for closed sections and the trial area.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class SectorGraphic : MaskableGraphic
    {
        private float _inner;
        private float _outer = 10f;
        private float _from;
        private float _to = 360f;

        public void SetShape(float inner, float outer, float fromDegrees, float toDegrees)
        {
            _inner = Mathf.Max(0f, inner);
            _outer = Mathf.Max(_inner, outer);
            _from = fromDegrees;
            _to = toDegrees;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float span = _to - _from;
            int segments = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(span) / 4f));
            for (int i = 0; i <= segments; i++)
            {
                // Compass degrees: 0 is up (+y), 90 is right (+x).
                float angle = (_from + span * i / segments) * Mathf.Deg2Rad;
                Vector2 direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                mesh.AddVert(direction * _outer, color, Vector2.zero);
                mesh.AddVert(direction * _inner, color, Vector2.zero);
            }

            for (int i = 0; i < segments; i++)
            {
                int first = i * 2;
                mesh.AddTriangle(first, first + 2, first + 1);
                mesh.AddTriangle(first + 1, first + 2, first + 3);
            }
        }
    }
}
