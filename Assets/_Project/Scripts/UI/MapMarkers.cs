using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.UI
{
    /// <summary>
    /// Important places to point at, on this computer: a challenge's signal (a beacon blazing, an owl's cry), a
    /// challenge you have found and not finished. The full map (<see cref="SurvivalGame.Menus.MapScreen"/>) draws them
    /// as dots and the compass strip (<see cref="CompassStrip"/>) as markers along the top. A marker with a key
    /// replaces the old one with that key; timed ones vanish on their own.
    /// </summary>
    public static class MapMarkers
    {
        public sealed class Marker
        {
            public string Key;
            public Vector3 Position;
            public string Label;
            public Color Color;
            /// <summary>Time.unscaledTime when it goes; 0 = until removed.</summary>
            public float Until;
        }

        private static readonly List<Marker> Active = new List<Marker>();

        public static IReadOnlyList<Marker> All
        {
            get
            {
                float now = Time.unscaledTime;
                Active.RemoveAll(marker => marker.Until > 0f && now > marker.Until);
                return Active;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active.Clear();
        }

        /// <summary>Adds or moves a marker. seconds &lt;= 0 keeps it until <see cref="Remove"/>.</summary>
        public static void Set(string key, Vector3 position, string label, Color color, float seconds = 0f)
        {
            Marker marker = Active.Find(m => m.Key == key);
            if (marker == null)
            {
                marker = new Marker { Key = key };
                Active.Add(marker);
            }

            marker.Position = position;
            marker.Label = label;
            marker.Color = color;
            marker.Until = seconds > 0f ? Time.unscaledTime + seconds : 0f;
        }

        public static void Remove(string key)
        {
            Active.RemoveAll(marker => marker.Key == key);
        }

        /// <summary>Removes every marker whose key starts with this (a new round).</summary>
        public static void Clear(string prefix = "")
        {
            Active.RemoveAll(marker => marker.Key.StartsWith(prefix));
        }
    }
}
