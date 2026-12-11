using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// A wooden ladder up a wall to a vantage point. The object stands at the foot of the ladder, against the wall,
    /// with +z pointing into the wall (the way a climber faces) and +y up. Walking into it grabs it; W and S climb;
    /// at the top the climber steps out onto the roof <see cref="ExitDistance"/> past the wall; walking off the top edge
    /// onto it climbs down. Jump pushes off, crouch lets go (see <see cref="SurvivalGame.Player.PlayerTraversal"/>).
    /// <para>
    /// Placed by KLEOS > Build Ladders (Editor/LadderBuilder); the rails and rungs are drawn here at start-up, with no
    /// colliders, so they never block shots, movement or the navigation.
    /// </para>
    /// </summary>
    public class Ladder : MonoBehaviour
    {
        private static readonly List<Ladder> _all = new List<Ladder>();

        [Tooltip("From the foot to the top of the wall, in meters.")]
        [SerializeField, Min(1f)] private float _height = 6f;
        [Tooltip("How far past the wall the climber steps out at the top, in meters.")]
        [SerializeField, Min(0.3f)] private float _exitDistance = 1f;
        [SerializeField, Min(0.3f)] private float _width = 0.7f;
        [Tooltip("Space between rungs, in meters.")]
        [SerializeField, Min(0.2f)] private float _rungSpacing = 0.4f;
        [SerializeField] private Material _material;

        /// <summary>Every ladder in the loaded scenes.</summary>
        public static IReadOnlyList<Ladder> All => _all;

        public float Height => _height;

        public float ExitDistance => _exitDistance;

        public float Width => _width;

        /// <summary>The foot of the ladder, at the wall.</summary>
        public Vector3 Foot => transform.position;

        /// <summary>The top of the wall the ladder leans on.</summary>
        public Vector3 Top => transform.position + Vector3.up * _height;

        /// <summary>Flat direction into the wall (the way a climber faces).</summary>
        public Vector3 Facing
        {
            get
            {
                Vector3 forward = transform.forward;
                forward.y = 0f;
                return forward.normalized;
            }
        }

        /// <summary>Editor only: sets the ladder up (the builder calls this).</summary>
        public void Setup(float height, float exitDistance, Material material)
        {
            _height = height;
            _exitDistance = exitDistance;
            _material = material;
        }

        private void OnEnable()
        {
            _all.Add(this);
        }

        private void OnDisable()
        {
            _all.Remove(this);
        }

        private void Start()
        {
            BuildVisuals();
        }

        private void BuildVisuals()
        {
            Transform root = new GameObject("Ladder Model").transform;
            root.SetParent(transform, false);
            float standOff = -0.12f;

            // The rails go a little past the top, as a real ladder does, so the top is easy to see.
            float railLength = _height + 0.9f;
            for (int side = -1; side <= 1; side += 2)
            {
                Part(root, new Vector3(side * _width * 0.5f, railLength * 0.5f, standOff), new Vector3(0.09f, railLength, 0.09f));
            }

            for (float y = 0.3f; y < _height + 0.4f; y += _rungSpacing)
            {
                Part(root, new Vector3(0f, y, standOff), new Vector3(_width, 0.05f, 0.06f));
            }
        }

        private void Part(Transform parent, Vector3 position, Vector3 scale)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(part.GetComponent<Collider>());
            part.name = "Ladder Part";
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            if (_material != null)
            {
                part.GetComponent<Renderer>().sharedMaterial = _material;
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.8f, 0.55f, 0.2f);
            Gizmos.DrawLine(Foot, Top);
            Gizmos.DrawLine(Top, Top + Facing * _exitDistance);
        }
    }
}
