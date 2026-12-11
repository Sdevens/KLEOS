using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// Where the roads are, for the road speed boost (<see cref="SurvivalGame.Player.PlayerController"/>). Outside the
    /// city: the "Road" paint on the island terrain (ring road, gate roads, the roads to the towns, the Beacon Road,
    /// the Sacred Ways), read once and kept as a grid. Inside the city: the four main avenues between their column rows
    /// (the city's streets are not painted). Maps without the island terrain have no roads.
    /// </summary>
    public static class RoadMap
    {
        private const string TerrainName = "Island Terrain";
        private const string RoadLayer = "Road";

        /// <summary>Half the width of a main avenue between its column rows, in meters.</summary>
        private const float AvenueHalfWidth = 14f;
        private const float AvenueStart = 135f;
        private const float AvenueEnd = 378f;

        /// <summary>Paint weight above which a spot counts as road.</summary>
        private const float RoadWeight = 0.45f;

        private static Terrain _terrain;
        private static bool[] _road;
        private static int _width;
        private static int _height;
        private static Vector3 _origin;
        private static Vector3 _size;
        private static bool _searched;
        private static int _searchFrame = -1000;

        /// <summary>True if this spot is on a road or a main city avenue.</summary>
        public static bool IsRoad(Vector3 position)
        {
            if (!Load())
            {
                return false;
            }

            if (IsOnAvenue(position))
            {
                return true;
            }

            int x = Mathf.FloorToInt((position.x - _origin.x) / _size.x * _width);
            int y = Mathf.FloorToInt((position.z - _origin.z) / _size.z * _height);
            if (x < 0 || y < 0 || x >= _width || y >= _height)
            {
                return false;
            }

            return _road[y * _width + x];
        }

        private static bool IsOnAvenue(Vector3 p)
        {
            float ax = Mathf.Abs(p.x), az = Mathf.Abs(p.z);
            return (ax <= AvenueHalfWidth && az >= AvenueStart && az <= AvenueEnd) ||
                   (az <= AvenueHalfWidth && ax >= AvenueStart && ax <= AvenueEnd);
        }

        // Finds the island terrain (again after a scene change) and reads its road paint once.
        private static bool Load()
        {
            if (_terrain != null && _road != null)
            {
                return true;
            }

            if (_searched && _terrain == null && Time.frameCount - _searchFrame < 300)
            {
                return false;
            }

            _searched = true;
            _searchFrame = Time.frameCount;
            _road = null;
            GameObject found = GameObject.Find(TerrainName);
            _terrain = found != null ? found.GetComponent<Terrain>() : null;
            if (_terrain == null)
            {
                return false;
            }

            TerrainData data = _terrain.terrainData;
            int layer = -1;
            for (int i = 0; i < data.terrainLayers.Length; i++)
            {
                if (data.terrainLayers[i] != null && data.terrainLayers[i].name == RoadLayer)
                {
                    layer = i;
                }
            }

            _width = data.alphamapWidth;
            _height = data.alphamapHeight;
            _origin = _terrain.transform.position;
            _size = data.size;
            _road = new bool[_width * _height];
            if (layer >= 0)
            {
                float[,,] maps = data.GetAlphamaps(0, 0, _width, _height);
                for (int y = 0; y < _height; y++)
                {
                    for (int x = 0; x < _width; x++)
                    {
                        _road[y * _width + x] = maps[y, x, layer] > RoadWeight;
                    }
                }
            }

            return true;
        }
    }
}
