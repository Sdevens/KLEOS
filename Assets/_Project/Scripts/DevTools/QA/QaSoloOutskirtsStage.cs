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
    /// A solo run's Trial 1 in the Outskirts: the start (sections, spawn, starting kit), what the world spawned (mobs,
    /// loot, satyr) and where, the mist walls, a teleport tour of every town, sight and challenge, winning each open
    /// challenge, and the sky.
    /// </summary>
    public static class QaSoloOutskirtsStage
    {
        public static IEnumerator Run(QaContext c)
        {
            yield return QaGame.StartSolo(c);
            if (QaGame.Phase != TrialPhase.Trial1 || Dev.Player == null)
            {
                c.Blocked = true;
                c.BlockedReason = "the solo run did not start";
                yield break;
            }

            Dev.GodMode = true;
            QaWalker.Drive(true);
            c.Check("Solo rules on", QaGame.Match.IsSolo && QaGame.Trials.IsSoloRun);
            c.Check("Solo plays 2 map sections", MapSections.Count == 2 && MapSections.Restricted, $"{MapSections.Count} sections");
            c.Check("Outskirts loaded, City not", QaGame.IsSceneLoaded("Outskirts") && !QaGame.IsSceneLoaded("City"));

            Vector3 spawn = Dev.Position;
            c.Check("You start in an open section", MapSections.IsOpen(spawn), $"at {spawn}");
            c.Check("You start on the ground", Mathf.Abs(QaGame.HeightAboveGround(spawn)) < 1.5f, $"{QaGame.HeightAboveGround(spawn):0.00} m above ground");
            c.Check("You start inside the playable ring", WorldLayout.IsPlayable(spawn));
            PlayerInventory inventory = Dev.Player.Inventory;
            int carried = inventory.PouchCount;
            for (int slot = 0; slot < inventory.HotbarSize; slot++)
            {
                carried += inventory.GetSlot(slot).IsEmpty ? 0 : 1;
            }

            c.Check("You start with only the wood axe", carried == 0 && inventory.AxeItem != null, $"{carried} other items");
            yield return c.Shot("trial1_hud");

            // What the world spawned, and that it keeps to the open sections.
            c.Fast();
            yield return c.WaitUntil(() => QaGame.LivingMobs().Count > 0, 20f);
            yield return c.Wait(3f);
            List<MobBrain> mobs = QaGame.LivingMobs();
            int outside = 0;
            foreach (MobBrain mob in mobs)
            {
                outside += MapSections.IsOpen(mob.transform.position) || mob.GetComponent<SatyrBrain>() != null ? 0 : 1;
            }

            c.CheckRange("Solo Trial 1 mob count (4 per character x2)", mobs.Count, 5, 12);
            c.Check("Mobs only in open sections", outside == 0, $"{outside} outside");

            int loose = 0;
            int looseOutside = 0;
            foreach (ItemPickup pickup in QaGame.Pickups())
            {
                loose++;
                looseOutside += MapSections.IsOpen(pickup.transform.position) ? 0 : 1;
            }

            c.Check("Loot on the ground", loose > 5, $"{loose} piles");
            c.Check("Loot only in open sections", looseOutside == 0, $"{looseOutside} outside");
            c.Check("At most one satyr", Object.FindObjectsByType<SatyrBrain>().Length <= 1);

            yield return MistWall(c);
            yield return Tour(c);
            yield return Challenges(c);
            yield return Sky(c);
            c.Normal();
        }

        // Walks at the mist wall from inside the open sections: it must stop you.
        private static IEnumerator MistWall(QaContext c)
        {
            float edge = MapSections.EndAngle;
            float inside = (edge - 6f) * Mathf.Deg2Rad;
            float beyond = (edge + 10f) * Mathf.Deg2Rad;
            Vector3 start = Dev.GroundNear(new Vector3(Mathf.Sin(inside), 0f, Mathf.Cos(inside)) * 500f);
            Vector3 target = new Vector3(Mathf.Sin(beyond), 0f, Mathf.Cos(beyond)) * 500f;
            Dev.TeleportTo(start, 0f);
            yield return c.Wait(0.5f);
            if (!MapSections.IsOpen(Dev.Position))
            {
                c.Skip("Mist wall stops you", "could not find a start inside the open sections");
                yield break;
            }

            yield return QaWalker.WalkTo(target, 1f, 8f);
            c.Check("Mist wall stops you", MapSections.IsOpen(Dev.Position), $"ended in section {MapSections.SectionOf(Dev.Position)}");
        }

        // Teleports to every town, sight and challenge loaded now: you must land on walkable ground and stay there.
        private static IEnumerator Tour(QaContext c)
        {
            List<string> bad = new List<string>();
            int visited = 0;
            foreach (DevPlace place in Dev.Places())
            {
                bool wanted = place.Group == DevPlaces.Towns || place.Group == DevPlaces.Sights ||
                              place.Group == DevPlaces.Challenges || place.Group == DevPlaces.Secrets ||
                              place.Group == DevPlaces.Gates && place.Name.EndsWith("outside");
                if (!wanted)
                {
                    continue;
                }

                visited++;
                Dev.TeleportTo(place);
                yield return c.Wait(0.8f);
                Vector3 at = Dev.Position;
                float height = QaGame.HeightAboveGround(at);
                bool onMesh = NavMesh.SamplePosition(at, out NavMeshHit _, 3f, NavMesh.AllAreas);
                if (height < -0.5f || height > 1.5f || !onMesh)
                {
                    bad.Add($"{place.Name} ({height:0.0} m above ground, NavMesh {(onMesh ? "yes" : "no")})");
                }

                if (place.Group == DevPlaces.Towns)
                {
                    yield return c.Shot("town_" + place.Name, false);
                }
            }

            c.Check("Teleport tour lands on walkable ground", bad.Count == 0 && visited > 10,
                bad.Count == 0 ? $"{visited} places" : string.Join("; ", bad));
            c.Human("Towns by eye", "Screenshots town_*: towns look whole, nothing floating, readable from the road.");
        }

        // Trial 1 challenges: open where their town is in play, shut behind the mist; each can be won and pays a sigil.
        private static IEnumerator Challenges(QaContext c)
        {
            ChallengeManager manager = ChallengeManager.Instance;
            if (!c.Check("Challenge manager present", manager != null))
            {
                yield break;
            }

            Dev.SetTimeOfDay(0.2f);
            yield return c.Wait(1f);
            int opened = 0;
            foreach (GodChallenge challenge in manager.Challenges)
            {
                if (challenge.Trial != 1)
                {
                    continue;
                }

                bool inPlay = challenge.IsBuilt && MapSections.IsOpen(challenge.Center);
                ChallengeStatus state = challenge.State.State;
                if (inPlay)
                {
                    opened++;
                    c.Check($"{challenge.God} open (its town is in play)", state != ChallengeStatus.Dormant, state.ToString());
                    Dev.TeleportTo(challenge.DevSpot, 0f);
                    yield return c.Wait(0.5f);
                    Dev.WinChallenge(challenge.God);
                    yield return c.Wait(3.5f);
                    bool sigil = false;
                    foreach (ItemPickup pickup in QaGame.Pickups())
                    {
                        // Most land at the altar; Athena's at the owl's perch.
                        sigil |= pickup.Item != null && pickup.Item.IsSigil && pickup.Item.God == challenge.God;
                    }

                    // It may drop where you stand and be picked up at once (into the pouch, or straight into a spell slot).
                    PlayerMagic magic = Dev.Player != null ? Dev.Player.GetComponent<PlayerMagic>() : null;
                    sigil |= magic != null && magic.FindSlot(challenge.God) >= 0;
                    ItemDefinition item = Dev.FindItem("Sigil" + challenge.God);
                    sigil |= item != null && Dev.Player.Inventory.GetCount(item) > 0;

                    c.Check($"{challenge.God} won: sigil lands at the altar", challenge.State.State == ChallengeStatus.Won && sigil,
                        $"state {challenge.State.State}, sigil {(sigil ? "found" : "missing")}");
                }
                else
                {
                    c.Check($"{challenge.God} shut (behind the mist)", state == ChallengeStatus.Dormant, state.ToString());
                }
            }

            c.Check("At least one Trial 1 challenge in play", opened > 0, $"{opened}");
        }

        private static IEnumerator Sky(QaContext c)
        {
            Dev.SetTimeOfDay(SkyClock.Midnight);
            yield return c.Wait(0.5f);
            c.Check("Midnight is night", SkyClock.IsNight, $"time {SkyClock.TimeOfDay:0.00}");
            yield return c.Shot("night", false);
            Dev.SetTimeOfDay(SkyClock.Noon);
            yield return c.Wait(0.5f);
            c.Check("Noon is day", SkyClock.IsDay);
            Dev.Storm(true);
            yield return c.Wait(1f);
            c.Check("A storm can be forced", SkyClock.IsStorm);
            yield return c.Shot("storm", false);
            Dev.Storm(false);
            yield return c.Wait(1f);
            c.Check("The storm can be ended", !SkyClock.IsStorm);
            c.Human("Sky by eye", "Screenshots night and storm: night dark blue but readable, storm dark with rain and fog.");
        }
    }
}
