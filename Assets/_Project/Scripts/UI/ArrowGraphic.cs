using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.UI
{
    /// <summary>
    /// A flat arrowhead pointing up (+y), sized by the rect. Turn the rect to point it. Used for the player on the
    /// full map.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ArrowGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            Vector2 tip = new Vector2(r.center.x, r.yMax);
            Vector2 left = new Vector2(r.xMin, r.yMin);
            Vector2 notch = new Vector2(r.center.x, r.yMin + r.height * 0.3f);
            Vector2 right = new Vector2(r.xMax, r.yMin);
            mesh.AddVert(tip, color, Vector2.zero);
            mesh.AddVert(left, color, Vector2.zero);
            mesh.AddVert(notch, color, Vector2.zero);
            mesh.AddVert(right, color, Vector2.zero);
            mesh.AddTriangle(0, 2, 1);
            mesh.AddTriangle(0, 3, 2);
        }
    }
}
