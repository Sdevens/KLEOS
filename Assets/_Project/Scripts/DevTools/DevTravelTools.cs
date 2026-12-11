using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.DevTools
{
    /// <summary>
    /// The F1 panel's TRAVEL section: teleport to any named place, back to where you were, flying and noclip with a
    /// speed, and the map hint (right-click on the M map teleports there). Drawn by <see cref="DevPanel"/>; the work
    /// is done by <see cref="Dev"/>.
    /// </summary>
    public static class DevTravelTools
    {
        private static string _group = DevPlaces.Towns;
        private static List<DevPlace> _places = new List<DevPlace>();
        private static float _collectedAt = -999f;
        private static Vector3? _before;
        private static string _x = "0";
        private static string _z = "0";

        public static void Draw()
        {
            GUILayout.BeginHorizontal();
            bool flying = GUILayout.Toggle(Dev.Flying, " Fly");
            if (flying != Dev.Flying)
            {
                Dev.Flying = flying;
            }

            bool noclip = GUILayout.Toggle(Dev.Noclip, " Noclip (through walls)");
            if (noclip != Dev.Noclip)
            {
                Dev.Noclip = noclip;
            }

            GUILayout.EndHorizontal();
            GUILayout.Label($"Fly speed {Dev.FlySpeed:0} m/s   (WASD along the camera, Space up, C down, Shift x3)");
            Dev.FlySpeed = GUILayout.HorizontalSlider(Dev.FlySpeed, 5f, 400f);
            GUILayout.Label("On the map (M): right-click anywhere to teleport there.");

            if (_before.HasValue && GUILayout.Button("Back to where I was before the last teleport"))
            {
                Vector3 back = _before.Value;
                _before = Dev.Position;
                Dev.TeleportTo(back, Dev.Body != null ? Dev.Body.transform.eulerAngles.y : 0f);
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("x", GUILayout.Width(12f));
            _x = GUILayout.TextField(_x, GUILayout.Width(60f));
            GUILayout.Label("z", GUILayout.Width(12f));
            _z = GUILayout.TextField(_z, GUILayout.Width(60f));
            if (GUILayout.Button("Go to x, z") && float.TryParse(_x, out float x) && float.TryParse(_z, out float z))
            {
                Remember();
                Dev.TeleportToMap(x, z);
            }

            GUILayout.EndHorizontal();
            Vector3 here = Dev.Position;
            GUILayout.Label($"You are at {here.x:0}, {here.y:0}, {here.z:0}  (r {new Vector2(here.x, here.z).magnitude:0} m)");

            if (Time.unscaledTime - _collectedAt > 2f)
            {
                _places = Dev.Places();
                _collectedAt = Time.unscaledTime;
            }

            int columns = 0;
            GUILayout.BeginHorizontal();
            foreach (string group in DevPlaces.GroupOrder)
            {
                if (!_places.Exists(p => p.Group == group))
                {
                    continue;
                }

                if (columns > 0 && columns % 3 == 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }

                columns++;
                if (GUILayout.Toggle(_group == group, group, GUI.skin.button))
                {
                    _group = group;
                }
            }

            GUILayout.EndHorizontal();
            foreach (DevPlace place in _places)
            {
                if (place.Group == _group && GUILayout.Button(place.Name))
                {
                    Remember();
                    Dev.TeleportTo(place);
                }
            }
        }

        public static void Remember()
        {
            if (Dev.Player != null)
            {
                _before = Dev.Position;
            }
        }
    }
}
