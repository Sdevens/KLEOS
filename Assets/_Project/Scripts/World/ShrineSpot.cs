using System.Collections.Generic;
using SurvivalGame.Magic;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// Where a god's magic challenge will be held in each town (a plaza, altar or special building). Nothing
    /// happens here yet: it only marks the spot, so the challenge can be added later without moving anything.
    /// </summary>
    public class ShrineSpot : MonoBehaviour
    {
        private static readonly List<ShrineSpot> Active = new List<ShrineSpot>();

        [SerializeField] private God _god;
        [Tooltip("Open ground around the spot kept clear for the challenge, in meters.")]
        [SerializeField, Min(1f)] private float _clearRadius = 8f;

        public static IReadOnlyList<ShrineSpot> All => Active;

        public God God => _god;
        public float ClearRadius => _clearRadius;

        /// <summary>Editor builders: fill in a new spot.</summary>
        public void Setup(God god, float clearRadius)
        {
            _god = god;
            _clearRadius = clearRadius;
        }

        public static ShrineSpot Find(God god)
        {
            foreach (ShrineSpot spot in Active)
            {
                if (spot.God == god)
                {
                    return spot;
                }
            }

            return null;
        }

        private void OnEnable()
        {
            Active.Add(this);
        }

        private void OnDisable()
        {
            Active.Remove(this);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.2f, _clearRadius);
        }
    }
}
