using System.IO;
using SurvivalGame.AI;
using SurvivalGame.Combat;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// Makes the solo-run mobs from the Spartoi prefab: Hoplite (shield, slow, heavy), Harpy (fast, hit and run)
    /// and the Minotaur (boss). They are saved in Resources/Mobs (the game loads them by name) and added to the
    /// network prefab list. Run it again to rebuild them: KLEOS > Build Solo Mobs.
    /// </summary>
    public static class SoloMobBuilder
    {
        private const string Source = "Assets/_Project/Prefabs/Spartoi.prefab";
        private const string Folder = "Assets/_Project/Resources/Mobs";
        private const string PrefabList = "Assets/DefaultNetworkPrefabs.asset";

        [MenuItem("KLEOS/Build Solo Mobs")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(Folder + "/Materials");
            AssetDatabase.Refresh();

            Save(BuildHoplite());
            Save(BuildHarpy());
            Save(BuildMinotaur());
            AssetDatabase.SaveAssets();
            Debug.Log("Solo mobs built: Hoplite, Harpy, Minotaur (Assets/_Project/Resources/Mobs).");
        }

        // ---------- The three mobs ----------

        private static GameObject BuildHoplite()
        {
            GameObject go = Clone("Hoplite");
            Color bronze = new Color(0.72f, 0.5f, 0.22f);
            Tint(go, "Hoplite", bronze);
            Transform model = go.transform.Find("Model");
            model.localScale = Vector3.one * 1.15f;
            Capsule(go, 0.55f, 2.2f);

            SetFloat(go.GetComponent<Health>(), "_maxHealth", 150f);
            SetFloat(go.GetComponent<MobMelee>(), "_damage", 22f);
            SetFloat(go.GetComponent<MobMelee>(), "_windup", 0.75f);
            SetFloat(go.GetComponent<MobMelee>(), "_reach", 2.6f);
            MobBrain brain = go.GetComponent<MobBrain>();
            SetFloat(brain, "_chaseSpeed", 3.8f);
            SetFloat(brain, "_attackStartRange", 2.4f);
            SetFloat(brain, "_heavyStagger", 1.4f);
            go.AddComponent<MobShield>();

            // The shield: a big bronze slab held out in front.
            GameObject shield = Box("Shield", model, new Vector3(0f, 1.0f, 0.6f), new Vector3(1.1f, 1.25f, 0.12f),
                new Color(0.55f, 0.36f, 0.14f), "Hoplite Shield");
            GameObject boss = Box("Shield Boss", shield.transform, new Vector3(0f, 0f, 1f), new Vector3(0.3f, 0.3f, 1.5f),
                bronze, "Hoplite Shield Boss");
            return go;
        }

        private static GameObject BuildHarpy()
        {
            GameObject go = Clone("Harpy");
            Color violet = new Color(0.52f, 0.3f, 0.7f);
            Tint(go, "Harpy", violet);
            Transform model = go.transform.Find("Model");
            model.localScale = Vector3.one * 0.8f;
            Capsule(go, 0.4f, 1.7f);

            SetFloat(go.GetComponent<Health>(), "_maxHealth", 28f);
            SetFloat(go.GetComponent<MobMelee>(), "_damage", 9f);
            SetFloat(go.GetComponent<MobMelee>(), "_windup", 0.3f);
            SetFloat(go.GetComponent<MobMelee>(), "_active", 0.12f);
            SetFloat(go.GetComponent<MobMelee>(), "_recovery", 0.35f);
            SetFloat(go.GetComponent<MobMelee>(), "_reach", 2.1f);
            MobBrain brain = go.GetComponent<MobBrain>();
            SetFloat(brain, "_chaseSpeed", 8.5f);
            SetFloat(brain, "_attackStartRange", 1.9f);
            SetFloat(brain, "_attackCooldown", 0.4f);
            SetFloat(brain, "_retreatSeconds", 1.8f);
            SetFloat(brain, "_detectionRange", 32f);
            SetFloat(brain, "_giveUpRange", 50f);
            SetFloat(brain, "_heavyStagger", 0.5f);
            SetFloat(brain, "_turnSpeed", 720f);
            go.GetComponent<NavMeshAgent>().acceleration = 40f;

            // Wings: two flat slabs swept up and back.
            Color feather = new Color(0.3f, 0.18f, 0.42f);
            Box("Wing L", model, new Vector3(-0.55f, 1.35f, -0.15f), new Vector3(0.9f, 0.05f, 0.4f), feather, "Harpy Wing", new Vector3(0f, 0f, 28f));
            Box("Wing R", model, new Vector3(0.55f, 1.35f, -0.15f), new Vector3(0.9f, 0.05f, 0.4f), feather, "Harpy Wing", new Vector3(0f, 0f, -28f));
            return go;
        }

        private static GameObject BuildMinotaur()
        {
            GameObject go = Clone("Minotaur");
            Color brown = new Color(0.36f, 0.22f, 0.14f);
            Tint(go, "Minotaur", brown);
            Transform model = go.transform.Find("Model");
            model.localScale = Vector3.one * 1.9f;
            Capsule(go, 0.95f, 3.8f);
            go.GetComponent<NavMeshAgent>().radius = 0.95f;
            go.GetComponent<NavMeshAgent>().height = 3.8f;

            Transform bar = go.transform.Find("Floating Health Bar");
            if (bar != null)
            {
                Object.DestroyImmediate(bar.gameObject);
            }

            SetFloat(go.GetComponent<Health>(), "_maxHealth", 900f);
            SetFloat(go.GetComponent<MobBrain>(), "_corpseTime", 8f);

            // Bulk: broad shoulders, a snout and two horns on the skull.
            Box("Shoulders", model, new Vector3(0f, 1.5f, 0f), new Vector3(1.15f, 0.4f, 0.55f), brown, "Minotaur Shoulders");
            Transform skull = FindDeep(go.transform, "Skull");
            Transform head = skull != null ? skull : model;
            Color bone = new Color(0.9f, 0.86f, 0.74f);
            Box("Snout", head, new Vector3(0f, -0.08f, 0.25f), new Vector3(0.22f, 0.2f, 0.3f), new Color(0.25f, 0.15f, 0.1f), "Minotaur Snout");
            Box("Horn L", head, new Vector3(-0.3f, 0.22f, 0f), new Vector3(0.08f, 0.45f, 0.08f), bone, "Minotaur Horn", new Vector3(0f, 0f, 38f));
            Box("Horn R", head, new Vector3(0.3f, 0.22f, 0f), new Vector3(0.08f, 0.45f, 0.08f), bone, "Minotaur Horn", new Vector3(0f, 0f, -38f));

            // Its own animation and thinking replace the ordinary mob's.
            MobVisuals visuals = go.GetComponent<MobVisuals>();
            if (visuals != null)
            {
                Object.DestroyImmediate(visuals);
            }

            go.AddComponent<MinotaurBoss>();
            go.AddComponent<BossVisuals>();
            return go;
        }

        // ---------- Helpers ----------

        private static GameObject Clone(string name)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = name;
            return instance;
        }

        private static void Save(GameObject instance)
        {
            string path = $"{Folder}/{instance.name}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);

            // A fresh network identity, so this prefab does not share the Spartoi's.
            NetworkObject identity = saved.GetComponent<NetworkObject>();
            SerializedObject serialized = new SerializedObject(identity);
            SerializedProperty hash = serialized.FindProperty("GlobalObjectIdHash");
            if (hash != null)
            {
                hash.uintValue = PathHash(path);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(saved);
            AddToNetworkPrefabs(saved);
        }

        // FNV-1a of the asset path: stable and different for each prefab.
        private static uint PathHash(string path)
        {
            uint hash = 2166136261u;
            foreach (char c in path)
            {
                hash = (hash ^ c) * 16777619u;
            }

            return hash;
        }

        private static void AddToNetworkPrefabs(GameObject prefab)
        {
            NetworkPrefabsList list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabList);
            if (list == null)
            {
                Debug.LogWarning("DefaultNetworkPrefabs.asset not found: add " + prefab.name + " to the network prefab list by hand.");
                return;
            }

            foreach (NetworkPrefab entry in list.PrefabList)
            {
                if (entry.Prefab == prefab)
                {
                    return;
                }
            }

            list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
        }

        // A coloured copy of the body material, saved as an asset so the prefab keeps it.
        private static void Tint(GameObject go, string name, Color color)
        {
            Transform body = FindDeep(go.transform, "Body");
            if (body == null)
            {
                return;
            }

            Renderer renderer = body.GetComponent<Renderer>();
            renderer.sharedMaterial = MakeMaterial(name + " Body", color, renderer.sharedMaterial);
        }

        private static Material MakeMaterial(string name, Color color, Material like)
        {
            string path = $"{Folder}/Materials/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            Material material = like != null ? new Material(like) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = color;
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Color color, string materialName,
            Vector3? euler = null)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            box.transform.localScale = scale;
            Renderer renderer = box.GetComponent<Renderer>();
            renderer.sharedMaterial = MakeMaterial(materialName + " " + name, color, renderer.sharedMaterial);
            return box;
        }

        private static void Capsule(GameObject go, float radius, float height)
        {
            CapsuleCollider capsule = go.GetComponent<CapsuleCollider>();
            capsule.radius = radius;
            capsule.height = height;
            capsule.center = new Vector3(0f, height * 0.5f, 0f);
        }

        private static void SetFloat(Object target, string field, float value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogWarning($"{target.GetType().Name} has no field {field}.");
                return;
            }

            property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }
    }
}
