using SurvivalGame.Effects;
using UnityEngine;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// A quiet clue on a dying tree (Demeter's orchard): a few dry leaves drift down from its crown, so you can spot
    /// the tree from a distance. It stops once the tree is watered. Looks only, runs on every computer.
    /// </summary>
    public class WitherCue : MonoBehaviour
    {
        private static readonly Color Leaf = new Color(0.72f, 0.5f, 0.2f);

        [SerializeField, Min(1f)] private float _seenWithin = 90f;
        [SerializeField, Min(0.1f)] private float _secondsBetweenLeaves = 0.12f;

        private Vector3 _crown;
        private float _next;

        /// <summary>True while the tree is still dying.</summary>
        public bool Withered { get; set; } = true;

        public void Init(Vector3 crown)
        {
            _crown = crown;
        }

        private void Update()
        {
            Camera eye = Camera.main;
            if (!Withered || eye == null || Time.time < _next ||
                (eye.transform.position - _crown).sqrMagnitude > _seenWithin * _seenWithin)
            {
                return;
            }

            _next = Time.time + _secondsBetweenLeaves * Random.Range(0.7f, 1.4f);
            Fx.Motes(_crown + Vector3.up * 0.6f, 3, Leaf, 2.6f, -0.7f, 3.5f);
        }
    }
}
