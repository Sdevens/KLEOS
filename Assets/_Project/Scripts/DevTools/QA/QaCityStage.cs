using System.Collections;
using System.Collections.Generic;
using SurvivalGame.AI;
using SurvivalGame.Inventory;
using SurvivalGame.Magic;
using SurvivalGame.Trials;
using SurvivalGame.World;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>
    /// Solo Trial 2 in the City: tougher, mixed mobs inside the wall, the district tour, the storm, and the four city
    /// challenges (Zeus only in a storm).
    /// </summary>
    public static class QaCityStage
    {
        public static IEnumerator Run(QaContext c)
        {
            if (QaGame.Phase != TrialPhase.Trial2)
            {
                c.Blocked = true;
                c.BlockedReason = "Trial 2 did not start";
                yield break;
            }

            QaWalker.Drive(true);
            Dev.GodMode = true;
            c.Check("Trial 2 is fought in the City", QaGame.Trials.Stage == TrialStage.City);
            c.Check("No mist walls in Trial 2", !MapSections.Restricted);
            c.Check("Trial 2 has a storm planned or running", SkyClock.IsStorm || SkyClock.StormSecondsLeft < 0f,
                $"storm seconds {SkyClock.StormSecondsLeft:0}");

            c.Fast();
            yield return c.WaitUntil(() => QaGame.LivingMobs().Count >= 8, 25f);
            List<MobBrain> mobs = QaGame.LivingMobs();
            int strays = 0;
            int newKinds = 0;
            foreach (MobBrain mob in mobs)
            {
                Vector3 p = mob.transform.position;
                strays += new Vector2(p.x, p.z).magnitude < 380f ? 0 : 1;
                string kind = QaGame.MobKind(mob);
                newKinds += kind.Contains("Hoplite") || kind.Contains("Harpy") ? 1 : 0;
            }

            c.CheckRange("Solo Trial 2 mob count (4 x3.2)", mobs.Count, 9, 16);
            c.Check("Hoplites or Harpies join from Trial 2", newKinds > 0, $"{newKinds} of {mobs.Count}");
            c.Check("City mobs stay inside the wall", strays == 0, $"{strays} outside");
            yield return c.Shot("trial2_hud");

            List<string> bad = new List<string>();
            int districts = 0;
            foreach (DevPlace place in Dev.Places())
            {
                if (place.Group != DevPlaces.Districts)
                {
                    continue;
                }

                districts++;
                Dev.TeleportTo(place);
                yield return c.Wait(0.8f);
                float height = QaGame.HeightAboveGround(Dev.Position);
                if (height < -0.5f || height > 1.5f || !NavMesh.SamplePosition(Dev.Position, out NavMeshHit _, 3f, NavMesh.AllAreas))
                {
                    bad.Add($"{place.Name} ({height:0.0} m)");
                }

                yield return c.Shot("district_" + place.Name, false);
            }

            c.Check("The four districts are loaded and walkable", districts == 4 && bad.Count == 0,
                $"{districts} districts{(bad.Count > 0 ? ": " + string.Join("; ", bad) : string.Empty)}");

            yield return Challenges(c);
            c.Normal();
        }

        private static IEnumerator Challenges(QaContext c)
        {
            ChallengeManager manager = ChallengeManager.Instance;
            Dev.Storm(false);
            yield return c.Wait(1f);
            GodChallenge zeus = manager.Find(God.Zeus);
            c.Check("Zeus waits for a storm", zeus != null && !zeus.AvailableNow);
            Dev.Storm(true);
            yield return c.Wait(1f);
            c.Check("Zeus opens in a storm", zeus != null && zeus.AvailableNow);
            yield return c.Shot("city_storm", false);

            foreach (GodChallenge challenge in manager.Challenges)
            {
                if (challenge.Trial != 2)
                {
                    continue;
                }

                c.Check($"{challenge.God} challenge open in Trial 2", challenge.IsBuilt && challenge.State.State != ChallengeStatus.Dormant,
                    challenge.State.State.ToString());
                Dev.TeleportTo(challenge.DevSpot, 0f);
                yield return c.Wait(0.4f);
                Dev.WinChallenge(challenge.God);
                yield return c.Wait(3.5f);
                bool sigil = false;
                foreach (ItemPickup pickup in QaGame.Pickups())
                {
                    sigil |= pickup.Item != null && pickup.Item.IsSigil && pickup.Item.God == challenge.God;
                }

                c.Check($"{challenge.God} won: its sigil appears", challenge.State.State == ChallengeStatus.Won && sigil,
                    $"state {challenge.State.State}");
            }

            Dev.Storm(false);
        }
    }
}
