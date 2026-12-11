using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Bots;
using SurvivalGame.Combat;
using SurvivalGame.Economy;
using SurvivalGame.Inventory;
using SurvivalGame.Magic;
using SurvivalGame.Match;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using SurvivalGame.World;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace SurvivalGame.DevTools
{
    /// <summary>
    /// The developer tools as code: everything the F1 panel does, callable by the automated QA suite and by scripts.
    /// Editor and development builds only (the panel and suite are never created in a release build). Calls that change
    /// the game are host only and return false (or do nothing) on a client; teleporting, flying and noclip move your own
    /// character, so they work anywhere (movement is owner-authoritative).
    /// </summary>
    public static class Dev
    {
        /// <summary>Named message that carries the host's time scale to every computer.</summary>
        public const string TimeScaleMessage = "KleosDevTimeScale";

        private static float _flySpeed = 40f;

        // ---------- Who and where ----------

        public static NetworkManager Network => NetworkManager.Singleton;

        public static bool IsHost => Network != null && Network.IsListening && Network.IsServer;

        /// <summary>This computer's own character, or null (title screen, observer before spawn).</summary>
        public static LocalPlayer Player
        {
            get
            {
                NetworkManager network = Network;
                NetworkObject mine = network != null && network.IsListening && network.LocalClient != null
                    ? network.LocalClient.PlayerObject
                    : null;
                return mine != null ? mine.GetComponent<LocalPlayer>() : null;
            }
        }

        public static PlayerController Body => Player != null ? Player.GetComponent<PlayerController>() : null;

        public static Vector3 Position => Player != null ? Player.transform.position : Vector3.zero;

        // ---------- Teleporting ----------

        /// <summary>Every named place loaded right now (see <see cref="DevPlaces"/>).</summary>
        public static List<DevPlace> Places()
        {
            return DevPlaces.Collect();
        }

        /// <summary>Teleports to the first place whose name contains the text. False if none is loaded.</summary>
        public static bool TeleportTo(string placeName)
        {
            return DevPlaces.TryFind(placeName, out DevPlace place) && TeleportTo(place);
        }

        public static bool TeleportTo(DevPlace place)
        {
            if (place.Group == DevPlaces.Merchants)
            {
                OpenMerchants(place.Point);
            }

            Vector3 point = place.Exact ? place.Point : GroundNear(place.Point);
            return TeleportTo(point, place.Yaw);
        }

        /// <summary>Puts your character exactly here (feet), facing yaw (degrees from north). Camera turns with it.</summary>
        public static bool TeleportTo(Vector3 feet, float yaw)
        {
            PlayerController body = Body;
            if (body == null)
            {
                return false;
            }

            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            body.Teleport(feet + Vector3.up * 0.05f, facing);
            body.GetComponent<PlayerLook>().SetAim(yaw, 0f);
            return true;
        }

        /// <summary>A map point (x, z): lands on walkable ground there, roofs and trees avoided where possible.</summary>
        public static bool TeleportToMap(float x, float z)
        {
            return TeleportTo(GroundNear(new Vector3(x, 0f, z)), Body != null ? Body.transform.eulerAngles.y : 0f);
        }

        /// <summary>
        /// Walkable ground near a point: from the sky straight down, then the nearest NavMesh within 12 m (so a roof or a
        /// tree top gives the ground beside it). A point already given a height is searched from just above it.
        /// </summary>
        public static Vector3 GroundNear(Vector3 point)
        {
            Vector3 start = Mathf.Abs(point.y) < 0.01f ? new Vector3(point.x, 900f, point.z) : point + Vector3.up * 3f;
            int mask = ~LayerMask.GetMask("Character", "UI", "Ignore Raycast");
            Vector3 ground = Physics.Raycast(start, Vector3.down, out RaycastHit hit, 2000f, mask, QueryTriggerInteraction.Ignore)
                ? hit.point
                : new Vector3(point.x, WorldLayout.GroundHeight(point), point.z);
            return NavMesh.SamplePosition(ground, out NavMeshHit nav, 12f, NavMesh.AllAreas) ? nav.position : ground;
        }

        /// <summary>The labyrinths of that group open (so the hidden hall and its merchant are usable).</summary>
        public static void OpenMerchants(Vector3 near)
        {
            if (!IsHost)
            {
                return;
            }

            TunnelGroup group = TunnelGroup.CityWall;
            float best = float.MaxValue;
            foreach (Tunnel tunnel in Tunnel.All)
            {
                float distance = (DevPlaces.MerchantSpot(tunnel) - near).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    group = tunnel.Group;
                }
            }

            foreach (Tunnel tunnel in Tunnel.All)
            {
                if (tunnel.Group == group && tunnel.Mode == TunnelMode.Loop)
                {
                    tunnel.ServerSetMode(TunnelMode.Open);
                }
            }
        }

        // ---------- Flying and noclip ----------

        /// <summary>Fly freely with no gravity: WASD along the camera, Space up, C down, Shift x3. Collides with walls.</summary>
        public static bool Flying
        {
            get => Body != null && Body.DevMover != null;
            set => SetMover(value, value && Body != null && Body.DevNoclip);
        }

        /// <summary>Flying that also passes through walls and the ground.</summary>
        public static bool Noclip
        {
            get => Body != null && Body.DevMover != null && Body.DevNoclip;
            set => SetMover(value || Flying, value);
        }

        /// <summary>Flying speed in meters per second (5 to 400).</summary>
        public static float FlySpeed
        {
            get => _flySpeed;
            set => _flySpeed = Mathf.Clamp(value, 5f, 400f);
        }

        /// <summary>Scripted flying for tests: while set, replaces the keys (x right, y up, z forward along the camera).</summary>
        public static Vector3? FlyInput { get; set; }

        private static void SetMover(bool on, bool noclip)
        {
            PlayerController body = Body;
            if (body == null)
            {
                return;
            }

            body.DevNoclip = on && noclip;
            body.DevMover = on ? FlyStep : (System.Func<float, Vector3>)null;
        }

        private static Vector3 FlyStep(float seconds)
        {
            LocalPlayer player = Player;
            if (player == null)
            {
                return Vector3.zero;
            }

            Vector3 input = FlyInput ?? ReadFlyKeys(player);
            PlayerLook look = player.Look;
            Quaternion view = Quaternion.Euler(look.Pitch, look.CameraYaw, 0f);
            Vector3 move = view * new Vector3(input.x, 0f, input.z) + Vector3.up * input.y;
            float boost = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed && !FlyInput.HasValue ? 3f : 1f;
            return Vector3.ClampMagnitude(move, 1f) * (_flySpeed * boost * seconds);
        }

        private static Vector3 ReadFlyKeys(LocalPlayer player)
        {
            Keyboard keys = Keyboard.current;
            if (keys == null || player.Look.IsMenuOpen)
            {
                return Vector3.zero;
            }

            float x = (keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f);
            float z = (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f);
            float y = (keys.spaceKey.isPressed ? 1f : 0f) - (keys.cKey.isPressed ? 1f : 0f);
            return new Vector3(x, y, z);
        }

        // ---------- Time ----------

        /// <summary>Game speed for everyone (0.1 to 10). The host sends it to every computer.</summary>
        public static float TimeScale => Time.timeScale;

        public static void SetTimeScale(float scale)
        {
            Time.timeScale = Mathf.Clamp(scale, 0.05f, 10f);
            NetworkManager network = Network;
            if (network == null || !network.IsListening || !network.IsServer)
            {
                return;
            }

            using FastBufferWriter writer = new FastBufferWriter(sizeof(float), Allocator.Temp);
            writer.WriteValueSafe(Time.timeScale);
            network.CustomMessagingManager.SendNamedMessageToAll(TimeScaleMessage, writer);
        }

        // ---------- Player ----------

        /// <summary>You take no damage.</summary>
        public static bool GodMode
        {
            get => Player != null && Player.Health.PreventDamage;
            set
            {
                if (Player != null)
                {
                    Player.Health.PreventDamage = value;
                }
            }
        }

        /// <summary>Host: full health and stamina.</summary>
        public static void Refill()
        {
            if (IsHost && Player != null)
            {
                Player.Health.RestoreFull();
                Player.Stamina.RestoreFull();
            }
        }

        /// <summary>Host: kills your own character (bypasses god mode and the damage switch).</summary>
        public static void KillMe()
        {
            if (IsHost && Player != null)
            {
                Player.Health.Kill();
            }
        }

        public static ItemDefinition FindItem(string name)
        {
            ItemDatabase database = Player != null ? Player.Inventory.Database : null;
            if (database == null)
            {
                return null;
            }

            foreach (ItemDefinition item in database.Items)
            {
                if (item != null && (string.Equals(item.DisplayName, name, System.StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(item.name, name, System.StringComparison.OrdinalIgnoreCase)))
                {
                    return item;
                }
            }

            return null;
        }

        /// <summary>Host: puts items in your pouch (auto-equip rules apply). False if the name is unknown.</summary>
        public static bool Give(string itemName, int count = 1)
        {
            ItemDefinition item = FindItem(itemName);
            if (!IsHost || item == null)
            {
                return false;
            }

            Player.Inventory.Add(item, count);
            return true;
        }

        /// <summary>Host: gives a sigil and equips it.</summary>
        public static bool GiveSigil(God god)
        {
            if (!IsHost || Player == null)
            {
                return false;
            }

            foreach (ItemDefinition item in Player.Inventory.Database.Items)
            {
                if (item != null && item.IsSigil && item.God == god)
                {
                    // A free spell slot takes it on pickup already (auto-equip); otherwise equip it over the selected one.
                    PlayerMagic magic = Player.GetComponent<PlayerMagic>();
                    Player.Inventory.Add(item, 1);
                    return magic.FindSlot(god) >= 0 || magic.ServerEquip(item);
                }
            }

            return false;
        }

        public static void AddCredits(int amount)
        {
            PlayerCredits wallet = Player != null ? Player.GetComponent<PlayerCredits>() : null;
            if (IsHost && wallet != null)
            {
                wallet.ServerAdd(amount, "Developer");
            }
        }

        // ---------- Match and trials ----------

        /// <summary>Host: a new match straight at trial 1, 2 or 3 (with whoever is in the room now).</summary>
        public static void StartAtTrial(int trial)
        {
            if (IsHost && TrialManager.Instance != null)
            {
                TrialManager.Instance.DevStartAt(trial);
            }
        }

        /// <summary>Host: ends this step now (trial, window, tunnel, countdown).</summary>
        public static void EndStep()
        {
            if (IsHost && TrialManager.Instance != null)
            {
                TrialManager.Instance.DevForceEnd();
            }
        }

        public static void SkipTimer()
        {
            if (IsHost && TrialManager.Instance != null)
            {
                TrialManager.Instance.DevSkipTimer();
            }
        }

        /// <summary>Host: trial timer length for timers that start from now (1, 0.5, 0.25, 0.1...).</summary>
        public static void SetTimerScale(float scale)
        {
            if (IsHost && TrialManager.Instance != null)
            {
                TrialManager.Instance.DurationScale = scale;
            }
        }

        // ---------- Sky ----------

        /// <summary>Host: 0 sunrise, 0.25 noon, 0.5 sunset, 0.75 midnight.</summary>
        public static void SetTimeOfDay(float day)
        {
            if (IsHost && SkyClock.Instance != null)
            {
                SkyClock.Instance.ServerSetTime(day);
            }
        }

        public static void Storm(bool on)
        {
            if (IsHost && TrialManager.Instance != null)
            {
                TrialManager.Instance.DevStorm(on);
            }
        }

        // ---------- Challenges ----------

        public static void OpenChallenge(God god)
        {
            if (IsHost && ChallengeManager.Instance != null)
            {
                ChallengeManager.Instance.DevOpen(god);
            }
        }

        public static void WinChallenge(God god)
        {
            if (IsHost && ChallengeManager.Instance != null)
            {
                ChallengeManager.Instance.DevComplete(god);
            }
        }

        // ---------- Spawning ----------

        /// <summary>Host: a mob of this kind (Spartoi, Hoplite, Harpy) at a point. Null if it can't.</summary>
        public static MobBrain SpawnMob(string kind, Vector3 at, float toughness = 1f)
        {
            MobSpawnManager spawner = MobSpawnManager.Instance;
            if (!IsHost || spawner == null)
            {
                return null;
            }

            MobBrain prefab = string.Equals(kind, "Spartoi", System.StringComparison.OrdinalIgnoreCase)
                ? spawner.AnyMobPrefab()
                : Resources.Load<MobBrain>("Mobs/" + kind);
            if (prefab == null)
            {
                return null;
            }

            Vector3 look = Player != null ? Player.transform.position - at : Vector3.forward;
            look.y = 0f;
            return spawner.SpawnMob(prefab, at, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity, toughness);
        }

        /// <summary>A walkable point this far in front of you.</summary>
        public static Vector3 SpotAhead(float distance)
        {
            if (Player == null)
            {
                return Vector3.zero;
            }

            Transform body = Player.transform;
            return BotBody.TryFindGround(body.position + body.forward * distance, 6f, out Vector3 ground)
                ? ground
                : body.position + body.forward * distance;
        }

        /// <summary>Host: adds a bot to the match (at a point, or its own seat).</summary>
        public static BotBrain AddBot(Vector3? at = null)
        {
            MatchManager match = MatchManager.Instance;
            if (!IsHost || match == null)
            {
                return null;
            }

            BotBrain bot = match.Bots.AddBot(at);
            if (bot != null && at.HasValue)
            {
                bot.ActsOutsideRounds = true;
                match.Enlist(bot.GetComponent<PlayerIdentity>());
            }

            return bot;
        }

        /// <summary>Host: kills up to this many living bots. Returns how many died.</summary>
        public static int KillBots(int count)
        {
            MatchManager match = MatchManager.Instance;
            if (!IsHost || match == null)
            {
                return 0;
            }

            int killed = 0;
            foreach (BotBrain bot in match.Bots.Bots)
            {
                if (killed >= count)
                {
                    break;
                }

                Health health = bot != null ? bot.GetComponent<Health>() : null;
                if (health != null && !health.IsDead)
                {
                    health.Kill();
                    killed++;
                }
            }

            return killed;
        }

        public static void RemoveAllBots()
        {
            MatchManager match = MatchManager.Instance;
            if (IsHost && match != null)
            {
                while (match.Bots.RemoveBot())
                {
                }
            }
        }
    }
}
