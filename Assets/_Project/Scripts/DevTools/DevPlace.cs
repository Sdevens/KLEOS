using UnityEngine;

namespace SurvivalGame.DevTools
{
    /// <summary>One named spot the developer tools can teleport to (a town, a gate, a merchant...).</summary>
    public readonly struct DevPlace
    {
        public DevPlace(string group, string name, Vector3 point, float yaw, bool exact = false)
        {
            Group = group;
            Name = name;
            Point = point;
            Yaw = yaw;
            Exact = exact;
        }

        /// <summary>The list heading: Towns, Districts, Sights, Secrets, Challenges, Gates, Tunnels, Merchants, Arena...</summary>
        public string Group { get; }

        public string Name { get; }

        /// <summary>The spot itself; teleporting finds walkable ground near it unless <see cref="Exact"/>.</summary>
        public Vector3 Point { get; }

        /// <summary>Which way to face on arrival, degrees from north.</summary>
        public float Yaw { get; }

        /// <summary>True for spots that must not be moved to nearby ground (inside a tunnel, at a stall).</summary>
        public bool Exact { get; }

        public override string ToString()
        {
            return $"{Group}: {Name}";
        }
    }
}
