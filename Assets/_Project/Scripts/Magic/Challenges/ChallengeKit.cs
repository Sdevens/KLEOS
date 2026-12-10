using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SurvivalGame.Magic
{
    /// <summary>
    /// Shared helpers for building challenge props from simple shapes (gray box) and for finding the places in the
    /// town and city scenes they stand in. Everything here is looks or lookups: the same result on every computer.
    /// </summary>
    public static class ChallengeKit
    {
        private static readonly Dictionary<Color, Material> Solid = new Dictionary<Color, Material>();
        private static readonly Dictionary<Color, Material> Clear = new Dictionary<Color, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Solid.Clear();
            Clear.Clear();
        }

        /// <summary>A named object under a named parent in a loaded scene, or null.</summary>
        public static Transform Find(string scene, string parent, string child, int skip = 0)
        {
            Scene loaded = SceneManager.GetSceneByName(scene);
            if (!loaded.IsValid() || !loaded.isLoaded)
            {
                return null;
            }

            foreach (GameObject root in loaded.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != parent)
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(child))
                    {
                        return t;
                    }

                    foreach (Transform c in t)
                    {
                        if (c.name == child && skip-- <= 0)
                        {
                            return c;
                        }
                    }
                }
            }

            return null;
        }

        /// <summary>All children with a name under a named parent, in scene order.</summary>
        public static List<Transform> FindAll(string scene, string parent, string child)
        {
            List<Transform> found = new List<Transform>();
            Transform holder = Find(scene, parent, null);
            if (holder != null)
            {
                foreach (Transform c in holder)
                {
                    if (child == null || c.name == child)
                    {
                        found.Add(c);
                    }
                }
            }

            return found;
        }

        /// <summary>The ground under a point (the first solid thing straight below), else the point.</summary>
        public static Vector3 Ground(Vector3 point, float above = 30f)
        {
            if (Physics.Raycast(point + Vector3.up * above, Vector3.down, out RaycastHit hit, above + 60f, ~0,
                    QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }

            return point;
        }

        /// <summary>The nearest walkable point (navigation mesh), else the ground under the point.</summary>
        public static Vector3 Walkable(Vector3 point, float radius = 8f)
        {
            return NavMesh.SamplePosition(point, out NavMeshHit hit, radius, NavMesh.AllAreas) ? hit.position : Ground(point);
        }

        /// <summary>"north-east" and so on, as seen from the middle of the island.</summary>
        public static string Compass(Vector3 point)
        {
            string[] names = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            float angle = Mathf.Repeat(Mathf.Atan2(point.x, point.z) * Mathf.Rad2Deg + 22.5f, 360f);
            return names[Mathf.Clamp((int)(angle / 45f), 0, 7)];
        }

        public static Material SolidMaterial(Color color, float glow = 0f)
        {
            Color key = new Color(color.r, color.g, color.b, glow);
            if (!Solid.TryGetValue(key, out Material material) || material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader) { color = color };
                if (material.HasProperty("_BaseColor"))
                {
                    material.SetColor("_BaseColor", color);
                }

                if (glow > 0f)
                {
                    SurvivalGame.World.GlowMaterial.Apply(material, color * glow);
                }

                Solid[key] = material;
            }

            return material;
        }

        public static Material ClearMaterial(Color color)
        {
            if (!Clear.TryGetValue(color, out Material material) || material == null)
            {
                material = new Material(Shader.Find("Sprites/Default")) { color = color };
                Clear[color] = material;
            }

            return material;
        }

        /// <summary>A gray-box shape under a parent, with no collider unless asked.</summary>
        public static GameObject Shape(Transform parent, PrimitiveType type, Color color, Vector3 position, Vector3 scale,
            float glow = 0f, bool collider = false, bool seeThrough = false)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            if (!collider)
            {
                Object.Destroy(shape.GetComponent<Collider>());
            }

            shape.transform.SetParent(parent, false);
            shape.transform.position = position;
            shape.transform.localScale = scale;
            Renderer renderer = shape.GetComponent<Renderer>();
            renderer.sharedMaterial = seeThrough ? ClearMaterial(color) : SolidMaterial(color, glow);
            if (seeThrough)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            return shape;
        }

        public static void Recolor(GameObject shape, Color color, float glow = 0f)
        {
            if (shape != null)
            {
                shape.GetComponent<Renderer>().sharedMaterial = SolidMaterial(color, glow);
            }
        }

        /// <summary>A small point light, for things that should be seen at night.</summary>
        public static Light Glow(Transform parent, Vector3 position, Color color, float range, float intensity)
        {
            GameObject go = new GameObject("Glow");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            return light;
        }

        /// <summary>An empty holder for a challenge's props, parented to a scene object so it goes when the scene unloads.</summary>
        public static Transform Holder(Transform sceneParent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(sceneParent, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            if (go.transform.lossyScale != Vector3.one)
            {
                // Never inherit a stretched parent: keep the holder at world scale 1. Un-parenting keeps the world
                // scale it had, so it must be set back to 1 (and the rotation and position cleared) afterwards.
                go.transform.SetParent(null, false);
                go.transform.localScale = Vector3.one;
                go.transform.position = Vector3.zero;
                go.transform.rotation = Quaternion.identity;
                SceneManager.MoveGameObjectToScene(go, sceneParent.gameObject.scene);
            }

            return go.transform;
        }

        /// <summary>A prop root (what E uses) at a point, with its challenge and number.</summary>
        public static ChallengeProp Prop(Transform holder, GodChallenge challenge, int index, Vector3 position, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(holder, false);
            go.transform.position = position;
            ChallengeProp prop = go.AddComponent<ChallengeProp>();
            prop.Setup(challenge, index);
            return prop;
        }
    }
}
