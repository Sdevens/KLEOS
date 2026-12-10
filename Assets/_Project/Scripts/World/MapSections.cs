using System;
using System.Collections.Generic;
using SurvivalGame.Trials;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// The island is cut into 8 pie slices of 45 degrees around the middle. Section 0 is centred on north
    /// (+z), then clockwise: 1 north-east, 2 east (+x), and so on. The four city gates stand at the centres of
    /// sections 0, 2, 4 and 6. A round uses a run of neighbouring sections (as many as there are characters,
    /// at least 2); the others are walled off during Trial 1. The city and colosseum are never restricted.
    /// Everything here is plain data every computer holds the same copy of (TrialManager syncs it).
    /// </summary>
    public static class MapSections
    {
        public const int Total = 8;
        public const float SectionDegrees = 45f;

        /// <summary>Inside this radius (the city and its wall) no section is ever closed.</summary>
        public const float CityRadius = 412f;

        /// <summary>Where the dividing walls stop (just past the invisible island edge).</summary>
        public const float OuterRadius = 606f;

        private static readonly string[] Names =
            { "North", "North-east", "East", "South-east", "South", "South-west", "West", "North-west" };

        private static int _start;
        private static int _count;
        private static int _shift;

        /// <summary>Developer panel (host): how many sections the next round uses. 0 = as many as characters.</summary>
        public static int ForcedCount { get; set; }

        /// <summary>Developer panel: draw the section boundaries.</summary>
        public static bool ShowBoundaries { get; set; }

        public static int Start => _start;

        /// <summary>Sections in play; 0 when no round has set them (lobby: the whole island is open).</summary>
        public static int Count => _count;

        public static bool IsAssigned => _count > 0;

        /// <summary>Raised on every computer when the sections change.</summary>
        public static event Action Changed;

        /// <summary>True while some sections are closed: a round with fewer than 8 sections, in Trial 1's area.</summary>
        public static bool Restricted
        {
            get
            {
                if (_count <= 0 || _count >= Total)
                {
                    return false;
                }

                TrialManager trials = TrialManager.Instance;
                return trials == null || trials.Stage == TrialStage.Outskirts;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _start = 0;
            _count = 0;
            _shift = 0;
            ForcedCount = 0;
            ShowBoundaries = false;
            Changed = null;
        }

        public static void Set(int start, int count)
        {
            int newStart = ((start % Total) + Total) % Total;
            int newCount = Mathf.Clamp(count, 0, Total);
            if (newStart == _start && newCount == _count)
            {
                return;
            }

            _start = newStart;
            _count = newCount;
            Changed?.Invoke();
        }

        /// <summary>Host only: which of the active sections the first character starts in (so solo is not always the same side).</summary>
        public static void SetSpawnShift(int shift)
        {
            _shift = Mathf.Max(0, shift);
        }

        public static void Clear()
        {
            Set(0, 0);
        }

        public static string SectionName(int section)
        {
            return Names[((section % Total) + Total) % Total];
        }

        /// <summary>The section a point lies in.</summary>
        public static int SectionOf(Vector3 point)
        {
            float angle = Mathf.Atan2(point.x, point.z) * Mathf.Rad2Deg;
            return ((Mathf.FloorToInt((angle + SectionDegrees * 0.5f) / SectionDegrees) % Total) + Total) % Total;
        }

        public static bool IsActiveSection(int section)
        {
            return _count <= 0 || (((section - _start) % Total) + Total) % Total < _count;
        }

        /// <summary>The sections in play, in order round the island.</summary>
        public static List<int> ActiveSections()
        {
            List<int> list = new List<int>();
            int count = _count <= 0 ? Total : _count;
            for (int i = 0; i < count; i++)
            {
                list.Add((_start + i) % Total);
            }

            return list;
        }

        /// <summary>True if a point may be used (spawned on, walked to): not in a closed section.</summary>
        public static bool IsOpen(Vector3 point)
        {
            if (!Restricted)
            {
                return true;
            }

            return point.x * point.x + point.z * point.z < CityRadius * CityRadius ||
                IsActiveSection(SectionOf(point));
        }

        /// <summary>True if a gate in the city wall at this point can be reached from the open sections.</summary>
        public static bool IsGateOpen(Vector3 mouth)
        {
            return !Restricted || IsActiveSection(SectionOf(mouth));
        }

        /// <summary>The compass angle (degrees) where the active run begins (the wall on its counter-clockwise side).</summary>
        public static float StartAngle => _start * SectionDegrees - SectionDegrees * 0.5f;

        /// <summary>The compass angle where the active run ends.</summary>
        public static float EndAngle => StartAngle + _count * SectionDegrees;

        /// <summary>A random flat point out in the open sections, in the Outskirts ring. Y is 0.</summary>
        public static Vector3 RandomOpenPoint(float innerRadius, float outerRadius)
        {
            List<int> active = ActiveSections();
            int section = active[UnityEngine.Random.Range(0, active.Count)];
            float degrees = section * SectionDegrees + UnityEngine.Random.Range(-0.5f, 0.5f) * SectionDegrees * 0.9f;
            float radius = UnityEngine.Random.Range(innerRadius, outerRadius);
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
        }

        /// <summary>
        /// The start spot of the nth of `characters` characters, spread evenly over the active sections: each section
        /// gets its share, and those sharing one are spaced along its arc. False before a round has set the sections.
        /// </summary>
        public static bool TryGetSpawn(int index, int characters, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (_count <= 0 || characters <= 0)
            {
                return false;
            }

            int slot = SlotOf(index, characters);
            int sharing = 0;
            int before = 0;
            for (int i = 0; i < characters; i++)
            {
                if (SlotOf(i, characters) == slot)
                {
                    sharing++;
                    if (i < index)
                    {
                        before++;
                    }
                }
            }

            int section = (_start + slot) % Total;
            float degrees = section * SectionDegrees - SectionDegrees * 0.5f + (before + 0.5f) / sharing * SectionDegrees;
            return WorldLayout.TryGetSpawnAtAngle(degrees, out position, out rotation);
        }

        private static int SlotOf(int index, int characters)
        {
            return (index * _count / characters + _shift) % _count;
        }
    }
}
