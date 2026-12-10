using System.Collections.Generic;
using SurvivalGame.Inventory;
using SurvivalGame.UI;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// Tells the person at this screen where they are: walking into a town or a city district shows its name in
    /// the banner, a sight gives a short notice. Hidden spots are never announced. Creates itself at startup.
    /// </summary>
    public class PlaceNames : MonoBehaviour
    {
        // The same place is not announced again until you have been away from it this long.
        private const float RepeatAfter = 120f;
        private const float CheckEvery = 0.5f;

        private readonly Dictionary<Landmark, float> _leftAt = new Dictionary<Landmark, float>();
        private readonly HashSet<Landmark> _inside = new HashSet<Landmark>();
        private readonly List<Landmark> _gone = new List<Landmark>();
        private float _nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject holder = new GameObject("Place Names");
            DontDestroyOnLoad(holder);
            holder.AddComponent<PlaceNames>();
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextCheck)
            {
                return;
            }

            _nextCheck = Time.unscaledTime + CheckEvery;
            PlayerInventory local = PlayerInventory.Local;
            if (local == null)
            {
                _inside.Clear();
                return;
            }

            Vector3 position = local.transform.position;
            foreach (Landmark place in Landmark.All)
            {
                if (place.Kind == LandmarkKind.Secret || !place.Contains(position) || !_inside.Add(place))
                {
                    continue;
                }

                if (_leftAt.TryGetValue(place, out float left) && Time.unscaledTime - left < RepeatAfter)
                {
                    continue;
                }

                if (place.Kind == LandmarkKind.Sight)
                {
                    HudMessages.Notify(place.DisplayName);
                }
                else
                {
                    HudMessages.Announce(place.DisplayName, place.Subtitle, HudTone.Gold, 2.6f);
                }
            }

            // Note when we leave a place, so walking in and out of its edge does not repeat the name.
            _gone.Clear();
            foreach (Landmark place in _inside)
            {
                if (place == null || !place.isActiveAndEnabled || !place.Contains(position))
                {
                    _gone.Add(place);
                }
            }

            foreach (Landmark place in _gone)
            {
                _inside.Remove(place);
                if (place != null)
                {
                    _leftAt[place] = Time.unscaledTime;
                }
            }
        }
    }
}
