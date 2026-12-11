using System.Collections;
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using SurvivalGame.Match;
using SurvivalGame.Menus;
using SurvivalGame.Stats;
using SurvivalGame.Trials;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>Game-level helpers the QA stages share: starting and leaving games, waiting for phases, finding things.</summary>
    public static class QaGame
    {
        public static MatchManager Match => MatchManager.Instance;
        public static TrialManager Trials => TrialManager.Instance;
        public static MenuManager Menus => MenuManager.Instance;

        public static TrialPhase Phase => Trials != null ? Trials.Phase : TrialPhase.Inactive;

        public static bool IsSceneLoaded(string name)
        {
            Scene scene = SceneManager.GetSceneByName(name);
            return scene.IsValid() && scene.isLoaded;
        }

        public static bool OnTitle => !GameSession.InGame && Menus != null && Menus.Top is MainMenuScreen;

        /// <summary>Leaves any game and waits for the title screen.</summary>
        public static IEnumerator ToTitle(QaContext c)
        {
            if (GameSession.InGame && GameSession.Instance != null)
            {
                GameSession.Instance.LeaveToMenu();
            }

            yield return c.WaitUntil(() => OnTitle && !LoadingOverlay.IsShowing, 60f);
            yield return c.WaitReal(0.5f);
        }

        /// <summary>Starts a solo run from the title and waits for Trial 1 to begin (after the intro).</summary>
        public static IEnumerator StartSolo(QaContext c)
        {
            yield return ToTitle(c);
            GameSession.Instance.StartSolo();
            yield return c.WaitUntil(() => Dev.Player != null && Match != null && Match.State == MatchState.Countdown, 60f);
            c.Check("Solo run starts (countdown)", c.LastWaitOk);
            yield return c.WaitUntil(() => Match != null && Match.State == MatchState.Playing && Phase == TrialPhase.Trial1, 40f);
            c.Check("Trial 1 begins after the intro", c.LastWaitOk, $"state {Match?.State}, phase {Phase}");
        }

        /// <summary>Waits for a phase (ending the steps before it with the dev tool if `push` is true).</summary>
        public static IEnumerator ReachPhase(QaContext c, TrialPhase phase, float realTimeout, bool push)
        {
            float stopAt = Time.realtimeSinceStartup + realTimeout;
            float nextPush = 0f;
            while (Phase != phase && Time.realtimeSinceStartup < stopAt)
            {
                if (push && Time.realtimeSinceStartup > nextPush && Trials != null && !Trials.IsBusy)
                {
                    Dev.EndStep();
                    nextPush = Time.realtimeSinceStartup + 1.5f;
                }

                yield return null;
            }
        }

        public static List<MobBrain> LivingMobs()
        {
            List<MobBrain> living = new List<MobBrain>();
            foreach (MobBrain mob in Object.FindObjectsByType<MobBrain>())
            {
                Health health = mob.GetComponent<Health>();
                if (mob.IsSpawned && health != null && !health.IsDead)
                {
                    living.Add(mob);
                }
            }

            return living;
        }

        public static string MobKind(MobBrain mob)
        {
            return MatchStats.MobName(mob.gameObject);
        }

        public static List<ItemPickup> Pickups()
        {
            List<ItemPickup> found = new List<ItemPickup>();
            foreach (ItemPickup pickup in Object.FindObjectsByType<ItemPickup>())
            {
                if (pickup.IsSpawned && pickup.CanInteract)
                {
                    found.Add(pickup);
                }
            }

            return found;
        }

        /// <summary>The nearest tunnel of the group that can be reached (open map section).</summary>
        public static Tunnel ReachableTunnel(TunnelGroup group, Vector3 from)
        {
            Tunnel best = null;
            float distance = float.MaxValue;
            foreach (Tunnel tunnel in Tunnel.All)
            {
                float d = (tunnel.MouthPoint - from).sqrMagnitude;
                if (tunnel.Group == group && tunnel.IsReachable && d < distance)
                {
                    best = tunnel;
                    distance = d;
                }
            }

            return best;
        }

        /// <summary>Height above the ground under a point (negative: under the ground), ignoring characters.</summary>
        public static float HeightAboveGround(Vector3 point)
        {
            int mask = ~LayerMask.GetMask("Character", "UI", "Ignore Raycast");
            return Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 200f, mask, QueryTriggerInteraction.Ignore)
                ? point.y - hit.point.y
                : 999f;
        }

        public static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
    }
}
