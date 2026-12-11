using System.Collections.Generic;
using SurvivalGame.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// KLEOS > Build Ladders: puts wooden ladders up the sides of tall structures with a flat top, so players can reach
    /// vantage points. Run after the Outskirts and City are built (the order is in CLAUDE.md); it replaces the ladders
    /// it made before and saves both scenes.
    /// <para>
    /// What gets one: the South Watchtower (always), a granary silo, the stoa roofs round the city's market squares,
    /// and a spread of the tallest flat-roofed houses, sheds and halls. Every ladder is checked before it is placed: a
    /// solid face the whole way up (no doorway or window behind it), room to climb, ground at the foot, and room to
    /// stand at the top with nothing (a parapet) in the way. Ladders keep a minimum distance from each other so each
    /// one is its own tactical choice rather than one of a cluster.
    /// </para>
    /// </summary>
    public static class LadderBuilder
    {
        private const string RootName = "Ladders";
        private const float MinHeight = 4f;
        private const float MaxHeight = 24f;

        /// <summary>Why the last spot tried was turned down (for checking the builder).</summary>
        public static string LastFailure { get; private set; } = string.Empty;

        public struct Spot
        {
            public GameObject Target;
            public Vector3 Foot;
            public Vector3 Facing;
            public float Height;
            public float Exit;
            public int Priority;
        }

        private struct SceneJob
        {
            public string Path;
            public int Count;
            public float Spacing;
        }

        private static readonly SceneJob[] Jobs =
        {
            new SceneJob { Path = "Assets/_Project/Scenes/Outskirts.unity", Count = 14, Spacing = 55f },
            new SceneJob { Path = "Assets/_Project/Scenes/City.unity", Count = 16, Spacing = 45f },
        };

        [MenuItem("KLEOS/Build Ladders")]
        public static void BuildLadders()
        {
            Material wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Wood.mat");
            var report = new System.Text.StringBuilder();
            foreach (SceneJob job in Jobs)
            {
                Scene scene = SceneManager.GetSceneByPath(job.Path);
                bool opened = !scene.isLoaded;
                if (opened)
                {
                    scene = EditorSceneManager.OpenScene(job.Path, OpenSceneMode.Additive);
                }

                int placed = BuildIn(scene, job, wood, report);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.AppendLine($"{scene.name}: {placed} ladders");
                if (opened)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            Debug.Log("[LadderBuilder]\n" + report);
        }

        private static int BuildIn(Scene scene, SceneJob job, Material wood, System.Text.StringBuilder report)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == RootName)
                {
                    Object.DestroyImmediate(root);
                }
            }

            Physics.SyncTransforms();
            Random.State saved = Random.state;
            Random.InitState(job.Path.GetHashCode());

            // Every candidate top in the scene, with the best ladder spot on it.
            var spots = new List<Spot>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (BoxCollider box in root.GetComponentsInChildren<BoxCollider>(true))
                {
                    int priority = PriorityOf(box.gameObject);
                    if (priority < 0 || Vector3.Dot(box.transform.up, Vector3.up) < 0.995f)
                    {
                        continue;
                    }

                    if (TryFindSpot(box, out Spot spot))
                    {
                        spot.Priority = priority;
                        spots.Add(spot);
                    }
                }
            }

            // Landmarks first, then the tallest tops, with a little chance mixed in; keep them apart.
            spots.Sort((a, b) =>
            {
                if (a.Priority != b.Priority)
                {
                    return b.Priority.CompareTo(a.Priority);
                }

                return (b.Height + Random.Range(0f, 3f)).CompareTo(a.Height + Random.Range(0f, 3f));
            });

            GameObject ladders = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(ladders, scene);
            var chosen = new List<Vector3>();
            foreach (Spot spot in spots)
            {
                if (chosen.Count >= job.Count)
                {
                    break;
                }

                bool crowded = false;
                foreach (Vector3 other in chosen)
                {
                    if (Vector3.Distance(other, spot.Foot) < job.Spacing)
                    {
                        crowded = true;
                        break;
                    }
                }

                if (crowded)
                {
                    continue;
                }

                chosen.Add(spot.Foot);
                GameObject ladder = new GameObject("Ladder (" + Describe(spot.Target) + ")");
                ladder.transform.SetParent(ladders.transform);
                ladder.transform.SetPositionAndRotation(spot.Foot, Quaternion.LookRotation(spot.Facing));
                ladder.AddComponent<Ladder>().Setup(spot.Height, spot.Exit, wood);
                report.AppendLine($"  {ladder.name}: {spot.Height:0.0} m at {spot.Foot:F0}");
            }

            Random.state = saved;
            return chosen.Count;
        }

        // 2: landmarks that always deserve one; 1: tall market roofs and silos; 0: any flat roof; -1: not a top.
        private static int PriorityOf(GameObject target)
        {
            Transform parent = target.transform.parent;
            string parentName = parent != null ? parent.name : string.Empty;
            switch (target.name)
            {
                case "Tower":
                    return parentName == "South Watchtower" ? 2 : -1;
                case "Silo Cap":
                case "Stoa Roof":
                    return 1;
                case "Roof":
                    return 0;
                default:
                    return -1;
            }
        }

        private static string Describe(GameObject target)
        {
            Transform t = target.transform;
            while (t.parent != null && (t.name == "Roof" || t.name == "House" || t.name == "Tower" || t.name == "Silo Cap"))
            {
                t = t.parent;
            }

            return t.name + " / " + target.name;
        }

        // Tries the four sides of the top, at the middle and toward each end, for a spot that passes every check.
        public static bool TryFindSpot(BoxCollider box, out Spot spot)
        {
            spot = default;
            Transform t = box.transform;
            Vector3 center = t.TransformPoint(box.center);
            Vector3 half = Vector3.Scale(box.size, t.lossyScale) * 0.5f;
            float topY = center.y + half.y;

            Vector3 right = Flat(t.right), forward = Flat(t.forward);
            var sides = new List<(Vector3 normal, Vector3 along, float depth, float length)>
            {
                (right, forward, half.x, half.z), (-right, forward, half.x, half.z),
                (forward, right, half.z, half.x), (-forward, right, half.z, half.x),
            };

            // Shuffle so ladders do not all face the same way.
            for (int i = sides.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (sides[i], sides[j]) = (sides[j], sides[i]);
            }

            float[] offsets = { 0f, -0.45f, 0.45f, -0.25f, 0.25f };
            foreach (var side in sides)
            {
                if (side.length < 0.8f)
                {
                    continue;
                }

                foreach (float offset in offsets)
                {
                    Vector3 edge = new Vector3(center.x, topY, center.z) + side.normal * side.depth + side.along * (offset * side.length);
                    if (TryAt(box, edge, side.normal, topY, out spot))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool TryAt(BoxCollider box, Vector3 edge, Vector3 outward, float topY, out Spot spot)
        {
            spot = default;
            Vector3 facing = -outward;

            // The wall, found just under the eaves (a roof may stick out past it).
            Vector3 outside = edge + outward * 1.6f;
            if (!Physics.Raycast(new Vector3(outside.x, topY - 1.5f, outside.z), facing, out RaycastHit face, 3.5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || face.normal.y > 0.3f)
            {
                LastFailure = "no wall under the edge";
                return false;
            }

            float wall = face.distance;

            // The ground where the climber stands, right at the wall (on a building's base step if it has one).
            Vector3 stance = outside + facing * (wall - 0.55f);
            if (!Physics.Raycast(new Vector3(stance.x, topY - 1.2f, stance.z), Vector3.down, out RaycastHit ground, MaxHeight + 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || ground.normal.y < 0.75f)
            {
                LastFailure = "no ground";
                return false;
            }

            float groundY = ground.point.y;
            float height = topY - groundY;
            if (height < MinHeight || height > MaxHeight)
            {
                LastFailure = "too short or tall";
                return false;
            }

            // A solid face the whole way up, at the same depth: no doorway, window or gap behind the ladder.
            for (float y = groundY + 0.4f; y < topY - 1.0f; y += 0.5f)
            {
                if (!Physics.Raycast(new Vector3(outside.x, y, outside.z), facing, out RaycastHit hit, wall + 0.5f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y > 0.3f)
                {
                    LastFailure = "face not solid";
                    return false;
                }

                if (Mathf.Abs(hit.distance - wall) > 0.35f)
                {
                    LastFailure = "face uneven";
                    return false;
                }
            }

            Vector3 foot = new Vector3(outside.x, groundY, outside.z) + facing * wall;

            // Room to climb in front of the face.
            Vector3 body = foot - facing * 0.6f;
            if (Physics.CheckCapsule(body + Vector3.up * 0.7f, body + Vector3.up * (height - 1.4f), 0.32f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                LastFailure = "no room to climb";
                return false;
            }

            // Room to stand on top, with a clear step from the ladder to it.
            float[] exits = { 0.9f, 1.3f, 1.8f };
            foreach (float exit in exits)
            {
                Vector3 land = foot + facing * exit;
                if (!Physics.Raycast(new Vector3(land.x, topY + 1.5f, land.z), Vector3.down, out RaycastHit floor, 2.2f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.8f ||
                    Mathf.Abs(floor.point.y - topY) > 0.35f)
                {
                    LastFailure = "no floor on top";
                    continue;
                }

                Vector3 stand = floor.point + Vector3.up * 0.05f;
                if (Physics.CheckCapsule(stand + Vector3.up * 0.45f, stand + Vector3.up * 1.4f, 0.4f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    LastFailure = "no room on top";
                    continue;
                }

                Vector3 over = new Vector3(foot.x, floor.point.y, foot.z) - facing * 0.4f;
                if (Physics.Raycast(over + Vector3.up * 0.35f, facing, exit + 0.4f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) ||
                    Physics.Raycast(over + Vector3.up * 1.2f, facing, exit + 0.4f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore))
                {
                    LastFailure = "blocked at the top";
                    continue;
                }

                spot = new Spot
                {
                    Target = box.gameObject,
                    Foot = foot,
                    Facing = facing,
                    Height = floor.point.y - groundY,
                    Exit = exit,
                };
                return true;
            }

            return false;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.normalized;
        }
    }
}
