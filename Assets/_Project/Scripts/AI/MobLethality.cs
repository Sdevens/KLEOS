using SurvivalGame.Combat;
using SurvivalGame.Player;
using UnityEngine;

namespace SurvivalGame.AI
{
    /// <summary>
    /// How deadly hostile mobs are to players and bots. Alone against the mobs they hit at full
    /// strength. In a match with two or more characters (people or bots) mobs hit for less and
    /// can never take anyone below a minimum health, so the fight stays between the players.
    /// Put one on the Match object to tune it; without one the defaults below are used.
    /// </summary>
    public class MobLethality : MonoBehaviour
    {
        private const float DefaultScale = 0.5f;
        private const float DefaultFloor = 15f;
        private const int DefaultMinPlayers = 2;

        [SerializeField] private bool _enabled = true;
        [Tooltip("Mob damage is multiplied by this when enough characters are in the match.")]
        [SerializeField, Range(0.05f, 1f)] private float _multiplayerDamageScale = DefaultScale;
        [Tooltip("A mob hit can't take anyone below this much health.")]
        [SerializeField, Min(0f)] private float _minimumHealth = DefaultFloor;
        [Tooltip("People and bots needed in the match for the softer rules to apply.")]
        [SerializeField, Min(2)] private int _minCharacters = DefaultMinPlayers;

        private static MobLethality _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        private void OnEnable()
        {
            _instance = this;
        }

        private void OnDisable()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>True when the match has enough characters for the softer rules.</summary>
        public static bool IsMultiplayer
        {
            get
            {
                if (_instance != null && !_instance._enabled)
                {
                    return false;
                }

                int needed = _instance != null ? _instance._minCharacters : DefaultMinPlayers;
                return PlayerIdentity.All.Count >= needed;
            }
        }

        /// <summary>Host only: the damage a mob really deals to this target for a swing worth this much.</summary>
        public static float Adjust(Health target, float damage)
        {
            if (!IsMultiplayer)
            {
                return damage;
            }

            float scale = _instance != null ? _instance._multiplayerDamageScale : DefaultScale;
            float floor = _instance != null ? _instance._minimumHealth : DefaultFloor;
            damage *= scale;

            // Never takes anyone below the floor. Blocks and armor only take more off.
            return Mathf.Min(damage, Mathf.Max(0f, target.Current - floor));
        }
    }
}
