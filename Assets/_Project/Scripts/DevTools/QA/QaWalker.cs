using System;
using System.Collections;
using SurvivalGame.Player;
using SurvivalGame.Trials;
using UnityEngine;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// Walks your own character the way a person would: presses the move keys (through
    /// <see cref="PlayerControls.TestMove"/>) and turns the camera toward each target, so tunnel swaps, walls, steps and
    /// mist walls act on it exactly as in play.
    /// </summary>
    public static class QaWalker
    {
        /// <summary>True when the last walk reached its goal.</summary>
        public static bool Arrived { get; private set; }

        /// <summary>Hands the character's buttons to the suite (true) or back to the keyboard (false).</summary>
        public static void Drive(bool on)
        {
            PlayerControls controls = Dev.Player != null ? Dev.Player.GetComponent<PlayerControls>() : null;
            if (controls != null)
            {
                controls.TestDriven = on;
                controls.TestMove = null;
            }
        }

        public static void Stop()
        {
            PlayerControls controls = Dev.Player != null ? Dev.Player.GetComponent<PlayerControls>() : null;
            if (controls != null)
            {
                controls.TestMove = Vector2.zero;
                controls.Sprint.Hold(false);
            }
        }

        public static void Face(Vector3 point)
        {
            LocalPlayer player = Dev.Player;
            if (player == null)
            {
                return;
            }

            Vector3 to = point - player.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.0001f)
            {
                player.Look.SetAim(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 0f);
            }
        }

        /// <summary>Runs (Shift held) straight at a point until within reach, `until` is true, or the real time runs out.</summary>
        public static IEnumerator WalkTo(Vector3 target, float reach, float realTimeout, Func<bool> until = null, bool run = true)
        {
            Arrived = false;
            LocalPlayer player = Dev.Player;
            PlayerControls controls = player != null ? player.GetComponent<PlayerControls>() : null;
            if (controls == null)
            {
                yield break;
            }

            float stopAt = Time.realtimeSinceStartup + realTimeout;
            while (Time.realtimeSinceStartup < stopAt && player != null)
            {
                Vector3 to = target - player.transform.position;
                to.y = 0f;
                if (to.magnitude <= reach || until != null && until())
                {
                    Arrived = true;
                    break;
                }

                Face(target);
                controls.Sprint.Hold(run);
                controls.TestMove = new Vector2(0f, 1f);
                yield return null;
            }

            Stop();
        }

        /// <summary>
        /// Follows a tunnel's way points from where you are to `lastIndex`, skipping the ones a swap has carried you
        /// past (as bots do). Reports the furthest space reached through `spaceSeen` (0 outside .. 3 exit nook).
        /// </summary>
        public static IEnumerator FollowTunnel(Tunnel tunnel, int lastIndex, float realTimeout, Action<int> spaceSeen, int fromIndex = 0)
        {
            Arrived = false;
            LocalPlayer player = Dev.Player;
            PlayerControls controls = player != null ? player.GetComponent<PlayerControls>() : null;
            if (controls == null)
            {
                yield break;
            }

            int index = fromIndex;
            float stopAt = Time.realtimeSinceStartup + realTimeout;
            while (Time.realtimeSinceStartup < stopAt && player != null)
            {
                Vector3 position = player.transform.position;
                int space = tunnel.SpaceOf(position);
                spaceSeen?.Invoke(space);
                while (space > 0 && index < tunnel.ExitIndex && tunnel.RouteSpace(index) < space)
                {
                    index++;
                }

                Vector3 to = tunnel.RoutePoint(index) - position;
                to.y = 0f;
                if (to.magnitude < 1.2f)
                {
                    if (index >= lastIndex)
                    {
                        Arrived = true;
                        break;
                    }

                    index++;
                    continue;
                }

                Face(tunnel.RoutePoint(index));
                controls.Sprint.Hold(true);
                controls.TestMove = new Vector2(0f, 1f);
                yield return null;
            }

            Stop();
        }
    }
}
