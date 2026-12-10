using System;
using System.Collections.Generic;
using SurvivalGame.Trials;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.AI
{
    /// <summary>One kind of mob a zone may hold, and how likely it is to be picked.</summary>
    [Serializable]
    public class MobChoice
    {
        [SerializeField] private MobBrain _prefab;
        [SerializeField, Min(0f)] private float _weight = 1f;

        public MobBrain Prefab => _prefab;
        public float Weight => _weight;
    }

    /// <summary>
    /// A rectangular part of the map (Forest, Fields, Ruins) that hostile mobs may spawn in.
    /// The spawn manager shares the mobs out between zones by their density.
    /// </summary>
    public class SpawnZone : MonoBehaviour
    {
        private const int Tries = 40;

        private static readonly List<SpawnZone> ActiveZones = new List<SpawnZone>();

        [Tooltip("Width (x) and depth (z) of the zone, in meters, around this object.")]
        [SerializeField] private Vector2 _size = new Vector2(60f, 100f);
        [Tooltip("Share of the hostile mobs that live here. 2 gets twice as many as 1; 0 gets none.")]
        [SerializeField, Min(0f)] private float _density = 1f;
        [Tooltip("The hostile mobs allowed here.")]
        [SerializeField] private MobChoice[] _allowedMobs;
        [Tooltip("Above 0: the zone is a ring (or disc) around this object instead of a rectangle. Outer radius, in meters.")]
        [SerializeField, Min(0f)] private float _radius;
        [Tooltip("Ring zones only: nothing closer than this to the middle.")]
        [SerializeField, Min(0f)] private float _innerRadius;
        [Tooltip("Which part of the match this zone is used in. Outside its stage it spawns nothing.")]
        [SerializeField] private TrialStage _stages = TrialStage.Outskirts;
        [Tooltip("Mob health and damage here are multiplied by this (the City is a little tougher).")]
        [SerializeField, Min(0.1f)] private float _toughness = 1f;
        [Tooltip("A satyr and Magic Source may appear here.")]
        [SerializeField] private bool _satyrsAllowed;

        public static IReadOnlyList<SpawnZone> All => ActiveZones;

        public float Density => _density;

        public Vector2 Size => _radius > 0f ? new Vector2(_radius * 2f, _radius * 2f) : _size;

        public float Toughness => _toughness;

        public bool SatyrsAllowed => _satyrsAllowed;

        /// <summary>True when the match is in a stage this zone belongs to.</summary>
        public bool IsOpen => TrialManager.Instance == null || (_stages & TrialManager.Instance.Stage) != 0;

        /// <summary>
        /// False if every part of this zone lies in a closed map section (so nothing can spawn here this round).
        /// Always true when no sections are closed.
        /// </summary>
        public bool TouchesOpenArea()
        {
            if (!SurvivalGame.World.MapSections.Restricted)
            {
                return true;
            }

            for (int i = 0; i < 16; i++)
            {
                if (SurvivalGame.World.MapSections.IsOpen(RandomGuess()))
                {
                    return true;
                }
            }

            return false;
        }

        public bool HasMobs => _allowedMobs != null && _allowedMobs.Length > 0;

        private void OnEnable()
        {
            ActiveZones.Add(this);
        }

        private void OnDisable()
        {
            ActiveZones.Remove(this);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveZones.Clear();
        }

        /// <summary>A random walkable spot inside the zone. False if none was found.</summary>
        public bool TryRandomPoint(out Vector3 point)
        {
            for (int i = 0; i < Tries; i++)
            {
                Vector3 guess = RandomGuess();

                // Closed map sections (walled off for this round) get nothing. Cheap, so before the NavMesh query.
                if (!SurvivalGame.World.MapSections.IsOpen(guess))
                {
                    continue;
                }

                guess.y = SurvivalGame.World.WorldLayout.GroundHeight(guess);
                // Never inside the walls past the island's edge, even if a zone is drawn over it.
                if (NavMesh.SamplePosition(guess, out NavMeshHit hit, 3f, NavMesh.AllAreas) &&
                    SurvivalGame.World.WorldLayout.IsPlayable(hit.position))
                {
                    point = hit.position;
                    return true;
                }
            }

            point = transform.position;
            return false;
        }

        private Vector3 RandomGuess()
        {
            if (_radius > 0f)
            {
                float angle = UnityEngine.Random.value * Mathf.PI * 2f;
                float distance = Mathf.Sqrt(Mathf.Lerp(_innerRadius * _innerRadius, _radius * _radius, UnityEngine.Random.value));
                return transform.position + new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
            }

            return transform.position + new Vector3(
                UnityEngine.Random.Range(-_size.x * 0.5f, _size.x * 0.5f), 0f,
                UnityEngine.Random.Range(-_size.y * 0.5f, _size.y * 0.5f));
        }

        /// <summary>Picks one of the allowed mobs by weight, or null if there are none.</summary>
        public MobBrain PickMob()
        {
            if (!HasMobs)
            {
                return null;
            }

            float total = 0f;
            foreach (MobChoice choice in _allowedMobs)
            {
                total += choice.Weight;
            }

            float roll = UnityEngine.Random.value * total;
            foreach (MobChoice choice in _allowedMobs)
            {
                roll -= choice.Weight;
                if (roll <= 0f && choice.Weight > 0f && choice.Prefab != null)
                {
                    return choice.Prefab;
                }
            }

            return _allowedMobs[0].Prefab;
        }

        private void DrawCircle(float radius)
        {
            Vector3 previous = transform.position + new Vector3(radius, 0.5f, 0f);
            for (int i = 1; i <= 48; i++)
            {
                float angle = i * Mathf.PI * 2f / 48f;
                Vector3 next = transform.position + new Vector3(Mathf.Cos(angle) * radius, 0.5f, Mathf.Sin(angle) * radius);
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.2f, 0.9f);
            if (_radius > 0f)
            {
                DrawCircle(_radius);
                if (_innerRadius > 0f)
                {
                    DrawCircle(_innerRadius);
                }

                return;
            }

            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.5f, new Vector3(_size.x, 1f, _size.y));
        }
    }
}
