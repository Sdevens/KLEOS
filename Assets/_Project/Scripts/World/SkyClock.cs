using Unity.Netcode;
using UnityEngine;

namespace SurvivalGame.World
{
    /// <summary>
    /// The time of day and the weather, shared by everyone. The host writes a few numbers (an anchor time, the sky's
    /// position then and how fast it moves; a storm's start and end); every computer works out the same sky from
    /// them, so nothing is sent while the sun moves. <see cref="SkyVisuals"/> draws it.
    /// The day position runs from 0 to 1: 0 is sunrise, 0.25 noon, 0.5 sunset, 0.75 midnight.
    /// A match is planned so its final trial begins shortly before a sunrise or sunset; the host re-aims the
    /// clock at each trial start (trials can end early), speeding it up or slowing it down a little.
    /// Lives on the Match object in TestMap, beside the Trial Manager.
    /// </summary>
    public class SkyClock : NetworkBehaviour
    {
        public const float Sunrise = 0f;
        public const float Noon = 0.25f;
        public const float Sunset = 0.5f;
        public const float Midnight = 0.75f;

        [Tooltip("Real seconds from sunrise to sunset (and from sunset to sunrise) at normal speed.")]
        [SerializeField, Min(10f)] private float _halfCycleSeconds = 900f;
        [Tooltip("Where the sky stands outside a match (lobby, practice).")]
        [SerializeField, Range(0f, 1f)] private float _lobbyTime = 0.18f;
        [Tooltip("Slowest and fastest the sky may move when it is re-aimed, as a multiple of normal speed.")]
        [SerializeField] private Vector2 _rateLimits = new Vector2(0.35f, 3f);
        [Tooltip("Final trial: the sunrise or sunset is aimed at this many seconds after it begins.")]
        [SerializeField, Min(0f)] private float _finaleLead = 120f;
        [Tooltip("Solo final trial (the boss): the sunrise or sunset comes this many seconds after it begins.")]
        [SerializeField, Min(0f)] private float _soloFinaleLead = 60f;

        private readonly NetworkVariable<double> _anchorTime = new NetworkVariable<double>();
        private readonly NetworkVariable<float> _anchorDay = new NetworkVariable<float>();
        private readonly NetworkVariable<float> _rate = new NetworkVariable<float>();
        private readonly NetworkVariable<float> _target = new NetworkVariable<float>(-1f);
        private readonly NetworkVariable<double> _stormStart = new NetworkVariable<double>();
        private readonly NetworkVariable<double> _stormEnd = new NetworkVariable<double>();

        public static SkyClock Instance { get; private set; }

        /// <summary>Real seconds from sunrise to the next sunrise at normal speed.</summary>
        public float CycleSeconds => _halfCycleSeconds * 2f;

        /// <summary>The day position on every computer: 0 sunrise, 0.25 noon, 0.5 sunset, 0.75 midnight.</summary>
        public static float TimeOfDay
        {
            get
            {
                SkyClock clock = Instance;
                if (clock == null || !clock.IsSpawned)
                {
                    return clock != null ? clock._lobbyTime : 0.18f;
                }

                return clock.DayAt(clock.Now);
            }
        }

        /// <summary>The sun is up (and not just touching the horizon).</summary>
        public static bool IsDay => SunHeight > 0.05f;

        /// <summary>The sun is down and the moon is up.</summary>
        public static bool IsNight => SunHeight < -0.05f;

        /// <summary>The sun's height, -1 (midnight) to 1 (noon).</summary>
        public static float SunHeight => Mathf.Sin(TimeOfDay * Mathf.PI * 2f);

        /// <summary>A storm is raging (darker sky, rain, lightning). Zeus's altar only answers then.</summary>
        public static bool IsStorm
        {
            get
            {
                SkyClock clock = Instance;
                if (clock == null || !clock.IsSpawned || clock._stormEnd.Value <= 0.0)
                {
                    return false;
                }

                double now = clock.Now;
                return now >= clock._stormStart.Value && now < clock._stormEnd.Value;
            }
        }

        /// <summary>0 to 1: how strongly the storm shows now (fades in and out over 6 s).</summary>
        public static float StormStrength
        {
            get
            {
                SkyClock clock = Instance;
                if (clock == null || !clock.IsSpawned || clock._stormEnd.Value <= 0.0)
                {
                    return 0f;
                }

                double now = clock.Now;
                float into = (float)(now - clock._stormStart.Value);
                float left = (float)(clock._stormEnd.Value - now);
                return Mathf.Clamp01(Mathf.Min(into, left) / 6f);
            }
        }

        /// <summary>Seconds of storm left, or until the storm starts (negative), or 0 when none is planned.</summary>
        public static float StormSecondsLeft
        {
            get
            {
                SkyClock clock = Instance;
                if (clock == null || !clock.IsSpawned || clock._stormEnd.Value <= 0.0)
                {
                    return 0f;
                }

                double now = clock.Now;
                if (now < clock._stormStart.Value)
                {
                    return -(float)(clock._stormStart.Value - now);
                }

                return Mathf.Max(0f, (float)(clock._stormEnd.Value - now));
            }
        }

        /// <summary>A name for the time, for the dev panel and hints.</summary>
        public static string Describe(float day)
        {
            day = Mathf.Repeat(day, 1f);
            if (day < 0.04f || day > 0.98f) return "sunrise";
            if (day < 0.2f) return "morning";
            if (day < 0.31f) return "noon";
            if (day < 0.46f) return "afternoon";
            if (day < 0.54f) return "sunset";
            if (day < 0.7f) return "evening";
            if (day < 0.82f) return "midnight";
            return "before dawn";
        }

        private double Now => NetworkManager != null ? NetworkManager.ServerTime.Time : 0.0;

        private float DayAt(double time)
        {
            float rate = _rate.Value <= 0f ? 1f : _rate.Value;
            float day = _anchorDay.Value + (float)((time - _anchorTime.Value) * rate / CycleSeconds);
            return Mathf.Repeat(day, 1f);
        }

        private void Awake()
        {
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            Instance = this;
            if (IsServer)
            {
                ServerSetTime(_lobbyTime);
            }
        }

        // A paused solo game: the sun and any storm wait too (they run on network time, which never stops).
        private void Update()
        {
            float paused = SurvivalGame.Match.GamePause.PausedDelta;
            if (!IsSpawned || !IsServer || paused <= 0f)
            {
                return;
            }

            _anchorTime.Value += paused;
            if (_stormEnd.Value > 0.0)
            {
                _stormStart.Value += paused;
                _stormEnd.Value += paused;
            }
        }

        public override void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            base.OnDestroy();
        }

        // ---------- Host ----------

        /// <summary>Host only: put the sky at a day position (0 sunrise, 0.25 noon, 0.5 sunset) moving at normal speed.</summary>
        public void ServerSetTime(float day)
        {
            if (!IsServer)
            {
                return;
            }

            _anchorTime.Value = Now;
            _anchorDay.Value = Mathf.Repeat(day, 1f);
            _rate.Value = 1f;
        }

        /// <summary>
        /// Host only, when Trial 1 begins: picks a sunrise or sunset finale at random and sets the clock so it comes
        /// `secondsToFinale` from now. The match starts in day or night as that requires.
        /// </summary>
        public void ServerPlanMatch(float secondsToFinale)
        {
            if (!IsServer)
            {
                return;
            }

            float target = Random.value < 0.5f ? Sunset : Sunrise;
            _target.Value = target;
            ServerSetTime(target - secondsToFinale / CycleSeconds);
        }

        /// <summary>
        /// Host only: aims the planned sunrise or sunset at `secondsFromNow` by changing how fast the sky moves
        /// (within limits, so it never jumps). Called at each trial start.
        /// </summary>
        public void ServerAim(float secondsFromNow)
        {
            if (!IsServer || _target.Value < 0f)
            {
                return;
            }

            float day = DayAt(Now);
            float ahead = Mathf.Repeat(_target.Value - day, 1f);
            if (ahead > 0.9f)
            {
                // Only just past it: the finale is here already, carry on at normal speed.
                ahead = 0f;
            }

            float wanted = ahead * CycleSeconds / Mathf.Max(1f, secondsFromNow);
            _anchorTime.Value = Now;
            _anchorDay.Value = day;
            _rate.Value = ahead <= 0f ? 1f : Mathf.Clamp(wanted, _rateLimits.x, _rateLimits.y);
        }

        /// <summary>Host only, when the final trial begins: the sunrise or sunset lands a little after.</summary>
        public void ServerAimFinale(bool solo)
        {
            ServerAim(solo ? _soloFinaleLead : _finaleLead);
        }

        /// <summary>Host only: a storm starts `delay` seconds from now and lasts `seconds`.</summary>
        public void ServerStorm(float delay, float seconds)
        {
            if (!IsServer)
            {
                return;
            }

            _stormStart.Value = Now + Mathf.Max(0f, delay);
            _stormEnd.Value = _stormStart.Value + Mathf.Max(5f, seconds);
        }

        /// <summary>Host only: no storm, none planned.</summary>
        public void ServerClearStorm()
        {
            if (!IsServer)
            {
                return;
            }

            _stormStart.Value = 0.0;
            _stormEnd.Value = 0.0;
        }

        /// <summary>Host only: back to the lobby sky.</summary>
        public void ServerReset()
        {
            if (!IsServer)
            {
                return;
            }

            _target.Value = -1f;
            ServerClearStorm();
            ServerSetTime(_lobbyTime);
        }
    }
}
