using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Bots;
using SurvivalGame.CameraRig;
using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using SurvivalGame.World;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.DevTools
{
    /// <summary>
    /// The F1 developer panel, for testing alone. It creates itself, so there is nothing to set
    /// up, and it only exists in the editor and development builds. Everything that changes the
    /// game is host only.
    /// </summary>
    public class DevPanel : MonoBehaviour
    {
        private const string TimeMessage = Dev.TimeScaleMessage;
        private const float Width = 380f;

        // The screen height the panel is laid out for; it scales with taller screens.
        private const float ReferenceHeight = 800f;

        private HitboxView _hitboxes;
        private LocalPlayer _player;
        private CustomMessagingManager _messaging;
        private Vector2 _scroll;
        private bool _isOpen;
        private GUIStyle _readout;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            // True in the editor and in builds made with "Development Build" ticked.
            if (!Debug.isDebugBuild)
            {
                return;
            }

            GameObject holder = new GameObject("Developer Tools");
            DontDestroyOnLoad(holder);
            holder.AddComponent<DevPanel>();
        }

        private void Awake()
        {
            _hitboxes = gameObject.AddComponent<HitboxView>();
            _hitboxes.enabled = false;
            SurvivalGame.Menus.MapScreen.DevClicked = world =>
            {
                DevTravelTools.Remember();
                Dev.TeleportToMap(world.x, world.y);
            };
        }

        private void OnEnable()
        {
            LocalPlayer.Spawned += Attach;
            LocalPlayer.Despawned += Detach;
        }

        private void OnDisable()
        {
            LocalPlayer.Spawned -= Attach;
            LocalPlayer.Despawned -= Detach;
            Time.timeScale = 1f;
        }

        private void Attach(LocalPlayer player)
        {
            _player = player;
            _isOpen = false;
        }

        private void Detach()
        {
            _player = null;
            _isOpen = false;
            AimCamera.MovePreview = false;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            ListenForTimeScale();

            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            {
                _isOpen = !_isOpen;
                if (_player != null)
                {
                    _player.Look.SetMenuOpen(this, _isOpen);
                }
            }
        }

        // Slow motion has to apply to everyone, or their screens drift apart.
        private void ListenForTimeScale()
        {
            NetworkManager network = NetworkManager.Singleton;
            CustomMessagingManager messaging = network != null && network.IsListening
                ? network.CustomMessagingManager
                : null;
            if (messaging == _messaging)
            {
                return;
            }

            _messaging = messaging;
            if (messaging != null && !network.IsServer)
            {
                messaging.RegisterNamedMessageHandler(TimeMessage, ReceiveTimeScale);
            }
        }

        private static void ReceiveTimeScale(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out float scale);
            Time.timeScale = scale;
        }

        private void OnGUI()
        {
            float scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            // Without a game (the title screen) there is a small panel for starting one and for lag.
            if (_player == null)
            {
                if (_isOpen)
                {
                    Rect offline = new Rect(10f, 10f, Width, Screen.height / scale - 20f);
                    DrawBackdrop(offline);
                    GUILayout.BeginArea(offline, GUI.skin.box);
                    _scroll = GUILayout.BeginScrollView(_scroll);
                    GUILayout.Label("DEVELOPER TOOLS  (F1 closes)");
                    DevNetworkTools.DrawOffline();
                    GUILayout.EndScrollView();
                    GUILayout.EndArea();
                }

                return;
            }

            if (Time.timeScale < 0.99f && !SurvivalGame.Match.GamePause.IsPaused || _hitboxes.enabled)
            {
                DrawTiming(Screen.width / scale, Screen.height / scale);
            }

            if (!_isOpen)
            {
                return;
            }

            Rect area = new Rect(10f, 10f, Width, Screen.height / scale - 20f);
            DrawBackdrop(area);
            GUILayout.BeginArea(area, GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("DEVELOPER TOOLS  (F1 closes)");
            if (GUILayout.Button("Close all", GUILayout.Width(80f)))
            {
                OpenSections.Clear();
                SaveSections();
            }

            GUILayout.EndHorizontal();
            _scroll = GUILayout.BeginScrollView(_scroll);

            MatchManager match = MatchManager.Instance;
            bool host = match != null && match.IsServer;
            if (host)
            {
                DrawQuick(match);
            }
            else
            {
                GUILayout.Label("Most tools are host only.");
            }

            if (Section("TRAVEL (TELEPORT, FLY, NOCLIP)"))
            {
                DevTravelTools.Draw();
            }

            if (Section("AUTOMATED QA SUITE"))
            {
                QA.QaRunner.DrawPanel(host);
            }

            if (Section("THE FATES (NARRATOR)"))
            {
                DevFatesTools.Draw(host);
            }

            if (Section("VIEW AND PLAYER"))
            {
                _hitboxes.enabled = GUILayout.Toggle(_hitboxes.enabled, " Show hitboxes");
                AimCamera.MovePreview = GUILayout.Toggle(AimCamera.MovePreview, " Move preview camera (side view of swings)");
                if (host)
                {
                    DrawPlayerTools();
                }
            }

            if (host)
            {
                DrawHostTools(match);
            }

            if (Section("NETWORK, STATS AND BATCHES"))
            {
                DevNetworkTools.Draw(match);
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        // A solid dark backing, so the HUD under the panel (goals, toasts) does not show through its words.
        private static void DrawBackdrop(Rect area)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.06f, 0.06f, 0.08f, 0.96f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = old;
        }

        // ---------- Sections ----------

        private const string SectionsKey = "KleosDevSections";
        private static HashSet<string> _openSections;

        private static HashSet<string> OpenSections
        {
            get
            {
                if (_openSections == null)
                {
                    _openSections = new HashSet<string>(PlayerPrefs.GetString(SectionsKey, "TRIALS").Split('|'));
                    _openSections.Remove(string.Empty);
                }

                return _openSections;
            }
        }

        private static void SaveSections()
        {
            PlayerPrefs.SetString(SectionsKey, string.Join("|", OpenSections));
        }

        // A category header that opens and closes on click; true while it is open.
        private static bool Section(string name)
        {
            bool open = OpenSections.Contains(name);
            GUILayout.Space(4f);
            if (GUILayout.Button((open ? "[-]  " : "[+]  ") + name, GUI.skin.box, GUILayout.ExpandWidth(true)))
            {
                open = !open;
                if (open)
                {
                    OpenSections.Add(name);
                }
                else
                {
                    OpenSections.Remove(name);
                }

                SaveSections();
            }

            return open;
        }

        // The tools used most, always at the top.
        private void DrawQuick(MatchManager match)
        {
            TrialManager trials = TrialManager.Instance;
            GUILayout.Label("QUICK");
            if (trials != null)
            {
                string clock = trials.HasClock ? $"  {Mathf.CeilToInt(trials.Remaining)} s" : string.Empty;
                GUILayout.Label($"{trials.Phase}{clock}   Alive {match.AliveCount}/{match.ContestantCount}   Damage {(Health.DamageEnabled ? "ON" : "OFF")}");
            }

            GUILayout.BeginHorizontal();
            bool god = GUILayout.Toggle(Dev.GodMode, " God mode");
            if (god != Dev.GodMode)
            {
                Dev.GodMode = god;
            }

            bool fly = GUILayout.Toggle(Dev.Flying, " Fly");
            if (fly != Dev.Flying)
            {
                Dev.Flying = fly;
            }

            bool noclip = GUILayout.Toggle(Dev.Noclip, " Noclip");
            if (noclip != Dev.Noclip)
            {
                Dev.Noclip = noclip;
            }

            if (GUILayout.Button("Refill"))
            {
                _player.Health.RestoreFull();
                _player.Stamina.RestoreFull();
            }

            GUILayout.EndHorizontal();
            if (trials != null && GUILayout.Button("End this step now (trial / window / tunnel / countdown)"))
            {
                trials.DevForceEnd();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Add 3 bots"))
            {
                for (int i = 0; i < 3; i++)
                {
                    SpawnBot(match);
                }
            }

            if (GUILayout.Button("Kill all bots"))
            {
                KillBots(match, 999);
            }

            if (GUILayout.Button("Spartoi"))
            {
                SpawnSpartoi();
            }

            GUILayout.EndHorizontal();
        }

        private static readonly float[] GameSpeeds = { 0.25f, 0.5f, 1f, 2f, 4f };
        private static readonly string[] GameSpeedNames = { "0.25x", "0.5x", "1x", "2x", "4x" };

        private void DrawPlayerTools()
        {
            GUILayout.Label($"Game speed (everyone): {Time.timeScale:0.##}x");
            int current = -1;
            for (int i = 0; i < GameSpeeds.Length; i++)
            {
                if (Mathf.Approximately(GameSpeeds[i], Time.timeScale))
                {
                    current = i;
                }
            }

            int picked = GUILayout.SelectionGrid(current, GameSpeedNames, GameSpeeds.Length);
            if (picked != current && picked >= 0)
            {
                Dev.SetTimeScale(GameSpeeds[picked]);
            }

            bool god = GUILayout.Toggle(Dev.GodMode, " God mode (you take no damage)");
            if (god != Dev.GodMode)
            {
                Dev.GodMode = god;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refill health and stamina"))
            {
                Dev.Refill();
            }

            if (GUILayout.Button("Kill me"))
            {
                Dev.KillMe();
            }

            GUILayout.EndHorizontal();
        }

        private void SpawnSpartoi()
        {
            MobBrain prefab = MobSpawnManager.Instance != null ? MobSpawnManager.Instance.AnyMobPrefab() : null;
            if (prefab != null)
            {
                MobSpawnManager.Instance.SpawnMob(prefab, FindSpotAhead(7f), Quaternion.LookRotation(-_player.transform.forward));
            }
            else if (MobSpawner.All.Count > 0)
            {
                MobSpawner.All[0].SpawnMob(FindSpotAhead(7f), Quaternion.LookRotation(-_player.transform.forward));
            }
        }

        private void DrawHostTools(MatchManager match)
        {
            TrialManager trials = TrialManager.Instance;
            if (Section("BOTS AND MOBS"))
            {
                GUILayout.Label($"Bot difficulty: {match.Bots.Difficulty}");
                match.Bots.Difficulty = (BotDifficulty)GUILayout.SelectionGrid((int)match.Bots.Difficulty,
                    new[] { "Easy", "Normal", "Hard" }, 3);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Spawn bot ahead"))
                {
                    SpawnBot(match);
                }

                if (GUILayout.Button("Remove newest bot"))
                {
                    match.Bots.RemoveBot();
                }

                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Kill 1 bot"))
                {
                    KillBots(match, 1);
                }

                int target = trials != null ? trials.EndsAtPlayersLeft : 0;
                if (target > 0 && GUILayout.Button($"Kill until {target + 1} left"))
                {
                    KillBots(match, match.AliveCount - (target + 1));
                }

                GUILayout.EndHorizontal();
                if (GUILayout.Button("Spawn Spartoi (hostile) in front of me"))
                {
                    SpawnSpartoi();
                }

                if (GUILayout.Button("Spawn satyr + Magic Source far ahead") && SatyrSpawner.Instance != null)
                {
                    SatyrSpawner.Instance.SpawnAt(FindSpotAhead(60f));
                }
            }

            if (trials != null)
            {
                if (Section("TRIALS"))
                {
                    DrawTrialTools(match, trials);
                }

                if (Section("MAP SECTIONS"))
                {
                    DrawSectionTools(trials);
                }

                if (Section("SOLO RUN AND MINOTAUR"))
                {
                    DrawSoloTools(trials, match);
                }

                if (Section("TUNNELS AND MERCHANT"))
                {
                    DrawTunnelTools(trials);
                }
            }

            if (Section("MAGIC"))
            {
                DrawMagicTools();
            }

            if (Section("SKY AND CHALLENGES"))
            {
                DevWorldTools.DrawSky();
                DevWorldTools.DrawChallenges();
            }

            if (Section("GIVE ITEM"))
            {
                GUILayout.Label("One per click:");
                int shown = 0;
                GUILayout.BeginHorizontal();
                foreach (ItemDefinition item in _player.Inventory.Database.Items)
                {
                    if (shown > 0 && shown % 2 == 0)
                    {
                        GUILayout.EndHorizontal();
                        GUILayout.BeginHorizontal();
                    }

                    shown++;
                    if (GUILayout.Button(item.DisplayName, GUILayout.Width(Width * 0.5f - 22f)))
                    {
                        _player.Inventory.Add(item, 1);
                    }
                }

                GUILayout.EndHorizontal();
            }
        }

        private static readonly float[] TimerSpeeds = { 1f, 0.5f, 0.25f, 0.1f };
        private static readonly string[] TimerSpeedNames = { "1x", "0.5x", "0.25x", "0.1x" };

        // Everything for testing the trials and the steps between them without a full match.
        private void DrawTrialTools(MatchManager match, TrialManager trials)
        {
            string clock = trials.HasClock ? $"  {Mathf.CeilToInt(trials.Remaining)} s left" : string.Empty;
            string trigger = trials.EndsAtPlayersLeft > 0 ? $"  (ends at {trials.EndsAtPlayersLeft} left)" : string.Empty;
            GUILayout.Label($"{trials.Phase}{clock}\nAlive {match.AliveCount} of {match.ContestantCount}{trigger}  " +
                $"Damage {(Health.DamageEnabled ? "ON" : "OFF")}");

            GUILayout.Label("Start a new match at:");
            GUILayout.BeginHorizontal();
            for (int trial = 1; trial <= 3; trial++)
            {
                if (GUILayout.Button($"Trial {trial}"))
                {
                    trials.DevStartAt(trial);
                }
            }

            GUILayout.EndHorizontal();

            if (GUILayout.Button("End this step now"))
            {
                trials.DevForceEnd();
            }

            if (trials.Phase == TrialPhase.Trial3 && !trials.IsSoloRun &&
                GUILayout.Button(trials.ArenaClosing ? $"Arena ring: {trials.ArenaRadius:0} m" : "Close the arena now (Trial 3 ring)"))
            {
                trials.DevCloseArena();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Skip the timer"))
            {
                trials.DevSkipTimer();
            }

            trials.Frozen = GUILayout.Toggle(trials.Frozen, " Freeze timer");
            GUILayout.EndHorizontal();
            int speed = 0;
            for (int i = 0; i < TimerSpeeds.Length; i++)
            {
                if (Mathf.Approximately(TimerSpeeds[i], trials.DurationScale))
                {
                    speed = i;
                }
            }

            GUILayout.Label("Timer length (applies to the next timer):");
            int picked = GUILayout.SelectionGrid(speed, TimerSpeedNames, 4);
            if (picked != speed)
            {
                trials.DurationScale = TimerSpeeds[picked];
            }
        }

        private void DrawTunnelTools(TrialManager trials)
        {
            if (GUILayout.Button("Walk me to the nearest tunnel mouth"))
            {
                MoveToTunnel(trials, false);
            }

            if (GUILayout.Button("Put me inside the nearest tunnel"))
            {
                MoveToTunnel(trials, true);
            }

            SurvivalGame.Economy.PlayerCredits wallet = _player != null ? _player.GetComponent<SurvivalGame.Economy.PlayerCredits>() : null;
            GUILayout.Label($"You have {(wallet != null ? wallet.Credits : 0)} credits");
            GUILayout.BeginHorizontal();
            foreach (int amount in new[] { 50, 200, 1000 })
            {
                if (GUILayout.Button($"+{amount}") && wallet != null)
                {
                    wallet.ServerAdd(amount, "Developer");
                }
            }

            GUILayout.EndHorizontal();
            if (GUILayout.Button("Go to the merchant (opens the nearest tunnel)"))
            {
                GoToMerchant(trials);
            }
        }

        // Solo run: one human, no bots. Start at any trial, and test the Minotaur.
        private void DrawSoloTools(TrialManager trials, MatchManager match)
        {
            GUILayout.Label($"Solo run now: {(trials.IsSoloRun ? "YES" : "no")}   Trial {SoloDirector.TrialNumber}   " +
                $"Kills {trials.RunKills}\nMob scale x{SoloDirector.MobCountScale:0.0}  toughness x{SoloDirector.MobToughnessScale:0.00}");

            GUILayout.BeginHorizontal();
            for (int trial = 1; trial <= 3; trial++)
            {
                if (GUILayout.Button($"Solo at Trial {trial}"))
                {
                    // Solo means nobody else: take the bots away first.
                    while (match.Bots.RemoveBot())
                    {
                    }

                    trials.DevStartAt(trial);
                }
            }

            GUILayout.EndHorizontal();

            MinotaurBoss boss = MinotaurBoss.Active;
            if (boss == null)
            {
                if (GUILayout.Button("Spawn the Minotaur in front of me (fights anywhere)"))
                {
                    BossFight.SpawnAt(FindSpotAhead(18f), Quaternion.LookRotation(-_player.transform.forward), true);
                }

                return;
            }

            GUILayout.Label($"Minotaur: phase {boss.Phase}  {Mathf.CeilToInt(boss.HealthCurrent)}/{Mathf.CeilToInt(boss.HealthMax)}  " +
                $"{boss.Action}{(boss.IsOpening ? "  (OPENING)" : string.Empty)}");
            if (GUILayout.Button("Skip boss phase (to the next one, or kill it)"))
            {
                boss.DevSkipPhase();
            }

            if (GUILayout.Button("Kill the Minotaur"))
            {
                boss.GetComponent<Health>().Kill();
            }
        }

        private static readonly string[] SectionChoices = { "Auto", "2", "3", "4", "5", "6", "7", "8" };

        // Map sections: how many of the 8 pie slices a round uses, and where the boundaries are.
        private void DrawSectionTools(TrialManager trials)
        {
            if (MapSections.IsAssigned)
            {
                List<int> active = MapSections.ActiveSections();
                string names = string.Empty;
                foreach (int section in active)
                {
                    names += (names.Length > 0 ? ", " : string.Empty) + MapSections.SectionName(section);
                }

                int gates = 0;
                foreach (Tunnel tunnel in Tunnel.All)
                {
                    gates += tunnel.Group == TunnelGroup.CityWall && tunnel.IsReachable ? 1 : 0;
                }

                GUILayout.Label($"{MapSections.Count} of 8 in play: {names}\nCity gates you can reach: {gates} of 4" +
                    (MapSections.Restricted ? string.Empty : "  (walls off: city or colosseum)"));
            }
            else
            {
                GUILayout.Label("No round: the whole island is open.");
            }

            int picked = MapSections.ForcedCount <= 0 ? 0 : Mathf.Clamp(MapSections.ForcedCount - 1, 0, SectionChoices.Length - 1);
            GUILayout.Label("Sections for the next round (Auto = one per character, 2 when solo):");
            int choice = GUILayout.SelectionGrid(picked, SectionChoices, 4);
            if (choice != picked)
            {
                MapSections.ForcedCount = choice == 0 ? 0 : choice + 1;
            }

            if (GUILayout.Button("Restart the match at Trial 1 with this setting"))
            {
                trials.DevStartAt(1);
            }

            MapSections.ShowBoundaries = GUILayout.Toggle(MapSections.ShowBoundaries,
                " Show section boundaries (green open, red wall, grey closed)");
        }

        // Sigils, Favor and ichor: everything needed to test each spell alone.
        private void DrawMagicTools()
        {
            SurvivalGame.Magic.PlayerMagic magic = _player != null ? _player.GetComponent<SurvivalGame.Magic.PlayerMagic>() : null;
            if (magic == null)
            {
                return;
            }

            GUILayout.Label($"Favor {magic.Favor}   Ichor {magic.Ichor:0}/{magic.IchorMax:0}");
            GUILayout.BeginHorizontal();
            for (int favor = 1; favor <= 5; favor++)
            {
                if (GUILayout.Button($"Favor {favor}"))
                {
                    magic.ServerSetFavor(favor);
                }
            }

            GUILayout.EndHorizontal();
            if (GUILayout.Button("Fill ichor and clear cooldowns"))
            {
                magic.ServerFillIchor();
            }

            GUILayout.Label("Give and equip a sigil (the last four are passives):");
            GUILayout.BeginHorizontal();
            int shown = 0;
            foreach (ItemDefinition item in _player.Inventory.Database.Items)
            {
                if (item == null || !item.IsSigil)
                {
                    continue;
                }

                if (shown > 0 && shown % 5 == 0)
                {
                    GUILayout.EndHorizontal();
                    GUILayout.BeginHorizontal();
                }

                shown++;
                if (GUILayout.Button(item.God.ToString()))
                {
                    _player.Inventory.Add(item, 1);
                    magic.ServerEquip(item);
                }
            }

            GUILayout.EndHorizontal();
        }

        private void GoToMerchant(TrialManager trials)
        {
            Tunnel tunnel = Tunnel.Nearest(trials.CurrentGroup, _player.transform.position);
            if (tunnel == null)
            {
                return;
            }

            // The hall is only open to walkers while the labyrinth is open.
            foreach (Tunnel other in Tunnel.All)
            {
                if (other.Group == tunnel.Group && other.Mode == TunnelMode.Loop)
                {
                    other.ServerSetMode(TunnelMode.Open);
                }
            }

            _player.GetComponent<PlayerRespawn>().Relocate(tunnel.StallTransform.position - Vector3.up * 0.9f, tunnel.transform.rotation);
        }

        private static void KillBots(MatchManager match, int count)
        {
            foreach (BotBrain bot in match.Bots.Bots)
            {
                if (count <= 0)
                {
                    break;
                }

                Health health = bot != null ? bot.GetComponent<Health>() : null;
                if (health != null && !health.IsDead)
                {
                    health.Kill();
                    count--;
                }
            }
        }

        private void MoveToTunnel(TrialManager trials, bool inside)
        {
            Tunnel tunnel = Tunnel.Nearest(trials.CurrentGroup, _player.transform.position);
            if (tunnel == null)
            {
                return;
            }

            Vector3 point = inside ? tunnel.transform.TransformPoint(0f, 0f, 9f) : tunnel.transform.TransformPoint(0f, 0f, -7f);
            _player.GetComponent<PlayerRespawn>().Relocate(point, tunnel.transform.rotation);
        }

        private void SpawnBot(MatchManager match)
        {
            BotBrain bot = match.Bots.AddBot(FindSpotAhead(8f));
            if (bot != null)
            {
                bot.ActsOutsideRounds = true;
                match.Enlist(bot.GetComponent<PlayerIdentity>());
            }
        }

        private Vector3 FindSpotAhead(float distance)
        {
            Transform body = _player.transform;
            BotBody.TryFindGround(body.position + body.forward * distance, 6f, out Vector3 ground);
            return ground;
        }

        // What your own swing is doing right now, and for how long.
        private void DrawTiming(float width, float height)
        {
            PlayerCombat combat = _player.Combat;
            string line = combat.Action.ToString();
            if (combat.Action == CombatAction.Attacking)
            {
                AttackDefinition attack = combat.CurrentAttack;
                float from = attack.Windup + combat.HitDelay;
                float to = attack.ActiveEnd + combat.HitDelay;
                string phase = combat.Elapsed < from ? "windup" : combat.Elapsed < to ? "ACTIVE" : "recovery";
                line = $"{attack.Name}  -  {phase}  {combat.Elapsed:0.00} / {attack.Duration:0.00} s" +
                    $"  (hits count {from:0.00} to {to:0.00})";
            }
            else if (combat.Action != CombatAction.Idle)
            {
                line += $"  {combat.Elapsed:0.00} s";
            }

            if (_readout == null)
            {
                _readout = new GUIStyle(GUI.skin.box) { fontSize = 14 };
            }

            GUI.Label(new Rect(width * 0.5f - 260f, height - 190f, 520f, 26f), line, _readout);
        }
    }
}
