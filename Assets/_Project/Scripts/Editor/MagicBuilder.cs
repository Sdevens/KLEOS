using System.Collections.Generic;
using System.IO;
using SurvivalGame.Inventory;
using SurvivalGame.Magic;
using UnityEditor;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// Makes the sigil items (one per god), the Blessing of Favor, their icons and pickup models, and adds them to the
    /// Item Database. Safe to run again: existing assets are updated, not duplicated. Menu: KLEOS > Build Magic Items.
    /// To add a god: add it to <see cref="God"/> and <see cref="SpellBook"/>, add a line to Sigils below, rerun.
    /// </summary>
    public static class MagicBuilder
    {
        private const string ItemFolder = "Assets/_Project/Data/Items";
        private const string IconFolder = "Assets/_Project/Data/Icons";
        private const string ModelFolder = "Assets/_Project/Prefabs/Items";

        private struct Sigil
        {
            public God God;
            public SigilClass Class;
            public string Asset;
            public string Name;
        }

        private static readonly Sigil[] Sigils =
        {
            new Sigil { God = God.Hephaestus, Class = SigilClass.Common, Asset = "SigilHephaestus", Name = "Sigil of Hephaestus" },
            new Sigil { God = God.Apollo, Class = SigilClass.Common, Asset = "SigilApollo", Name = "Sigil of Apollo" },
            new Sigil { God = God.Hermes, Class = SigilClass.Common, Asset = "SigilHermes", Name = "Sigil of Hermes" },
            new Sigil { God = God.Demeter, Class = SigilClass.Common, Asset = "SigilDemeter", Name = "Sigil of Demeter" },
            new Sigil { God = God.Zeus, Class = SigilClass.Unique, Asset = "SigilZeus", Name = "Sigil of Zeus" },
            new Sigil { God = God.Artemis, Class = SigilClass.Common, Asset = "SigilArtemis", Name = "Sigil of Artemis" },
            new Sigil { God = God.Athena, Class = SigilClass.Common, Asset = "SigilAthena", Name = "Sigil of Athena" },
            new Sigil { God = God.Ares, Class = SigilClass.Rare, Asset = "SigilAres", Name = "Sigil of Ares" },
            new Sigil { God = God.Poseidon, Class = SigilClass.Unique, Asset = "SigilPoseidon", Name = "Sigil of Poseidon" },
            new Sigil { God = God.Hades, Class = SigilClass.Unique, Asset = "SigilHades", Name = "Sigil of Hades" },
            new Sigil { God = God.Heracles, Class = SigilClass.Common, Asset = "SigilHeracles", Name = "Sigil of Heracles" },
            new Sigil { God = God.Atalanta, Class = SigilClass.Common, Asset = "SigilAtalanta", Name = "Sigil of Atalanta" },
            new Sigil { God = God.Asclepius, Class = SigilClass.Common, Asset = "SigilAsclepius", Name = "Sigil of Asclepius" },
            new Sigil { God = God.Hecate, Class = SigilClass.Common, Asset = "SigilHecate", Name = "Sigil of Hecate" },
        };

        [MenuItem("KLEOS/Build Magic Items")]
        public static void Build()
        {
            Directory.CreateDirectory(IconFolder);
            Directory.CreateDirectory(ModelFolder);
            AssetDatabase.Refresh();

            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemFolder + "/ItemDatabase.asset");
            List<ItemDefinition> created = new List<ItemDefinition>();
            foreach (Sigil sigil in Sigils)
            {
                SpellBook.Spell spell = SpellBook.Get(sigil.God);
                string kind = spell.Kind == SpellKind.Passive ? "A passive blessing: put it in a spell slot and it works on its own (R skips it)." :
                    spell.Kind == SpellKind.Beam ? "Hold F to channel a beam." :
                    spell.Kind == SpellKind.Bolt ? "Tap F to fire a bolt." : "Tap F to use it.";
                string rarity = sigil.Class == SigilClass.Unique ? "Unique: only one exists in a match, and everyone sees who holds it." :
                    sigil.Class == SigilClass.Rare ? "Rare." : "Common.";
                string text = $"A carved stone sigil of {sigil.God}. {spell.Text}\n\n{kind}\n{rarity}";
                created.Add(MakeItem(sigil.Asset, sigil.Name, text, spell.Color, ItemType.Sigil, sigil.God, sigil.Class,
                    sigil.God.ToString()));
            }

            created.Add(MakeItem("BlessingOfFavor", "Blessing of Favor",
                "A prayer bought from the black market. Raises your Favor by one (up to 5): stronger spells, a bigger ichor pool, faster refill. Used at once.",
                new Color(1f, 0.85f, 0.4f), ItemType.Blessing, God.None, SigilClass.Common, "Blessing"));

            if (database != null)
            {
                SerializedObject serialized = new SerializedObject(database);
                SerializedProperty items = serialized.FindProperty("_items");
                foreach (ItemDefinition item in created)
                {
                    bool present = false;
                    for (int i = 0; i < items.arraySize; i++)
                    {
                        if (items.GetArrayElementAtIndex(i).objectReferenceValue == item)
                        {
                            present = true;
                        }
                    }

                    if (!present)
                    {
                        items.arraySize++;
                        items.GetArrayElementAtIndex(items.arraySize - 1).objectReferenceValue = item;
                    }
                }

                serialized.ApplyModifiedProperties();
                EditorUtility.SetDirty(database);
            }
            else
            {
                Debug.LogError("Item Database not found at " + ItemFolder);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Magic items built: {created.Count} items.");
        }

        private static ItemDefinition MakeItem(string asset, string title, string description, Color color, ItemType type,
            God god, SigilClass sigilClass, string shortName)
        {
            string path = $"{ItemFolder}/{asset}.asset";
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(item, path);
            }

            Sprite icon = MakeIcon(asset, color, type == ItemType.Sigil);
            GameObject model = MakeModel(asset, color, type == ItemType.Sigil);

            SerializedObject so = new SerializedObject(item);
            so.FindProperty("_displayName").stringValue = title;
            so.FindProperty("_shortName").stringValue = shortName;
            so.FindProperty("_description").stringValue = description;
            so.FindProperty("_color").colorValue = color;
            so.FindProperty("_icon").objectReferenceValue = icon;
            so.FindProperty("_model").objectReferenceValue = model;
            so.FindProperty("_type").enumValueIndex = (int)type;
            so.FindProperty("_maxStack").intValue = type == ItemType.Sigil ? 1 : 5;
            so.FindProperty("_god").enumValueIndex = (int)god;
            so.FindProperty("_sigilClass").enumValueIndex = (int)sigilClass;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(item);
            return item;
        }

        // A dark rounded tile with the god's colour as a glowing rune: a ring and a bar.
        private static Sprite MakeIcon(string asset, Color color, bool sigil)
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color stone = new Color(0.28f, 0.28f, 0.3f, 1f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - size * 0.5f + 0.5f;
                    float dy = y - size * 0.5f + 0.5f;
                    bool inside = Mathf.Abs(dx) < 26f && Mathf.Abs(dy) < 28f;
                    Color pixel = inside ? stone : Color.clear;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    bool ring = radius > 12f && radius < 16f;
                    bool bar = Mathf.Abs(dx) < 3f && Mathf.Abs(dy) < 20f;
                    bool cross = !sigil && Mathf.Abs(dy) < 3f && Mathf.Abs(dx) < 20f;
                    if (inside && (ring || bar || cross))
                    {
                        pixel = color;
                    }

                    texture.SetPixel(x, y, pixel);
                }
            }

            texture.Apply();
            string path = $"{IconFolder}/{asset}Icon.png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Material SavedMaterial(string name, Color color, bool glows)
        {
            string path = $"{ModelFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            if (glows)
            {
                SurvivalGame.World.GlowMaterial.Apply(material, color * 2.2f);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        // A small stone tablet with a glowing rune, lying flat.
        private static GameObject MakeModel(string asset, Color color, bool sigil)
        {
            string path = $"{ModelFolder}/{asset}Model.prefab";
            GameObject root = new GameObject(asset + "Model");
            Material stone = SavedMaterial("SigilStone", new Color(0.3f, 0.3f, 0.32f), false);
            Material glow = SavedMaterial(asset + "Glow", color, true);

            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(slab.GetComponent<Collider>());
            slab.transform.SetParent(root.transform, false);
            slab.transform.localScale = new Vector3(0.34f, 0.07f, 0.44f);
            slab.GetComponent<Renderer>().sharedMaterial = stone;

            GameObject rune = GameObject.CreatePrimitive(sigil ? PrimitiveType.Cylinder : PrimitiveType.Sphere);
            Object.DestroyImmediate(rune.GetComponent<Collider>());
            rune.transform.SetParent(root.transform, false);
            rune.transform.localPosition = new Vector3(0f, 0.045f, 0f);
            rune.transform.localScale = sigil ? new Vector3(0.2f, 0.01f, 0.2f) : new Vector3(0.18f, 0.18f, 0.18f);
            rune.GetComponent<Renderer>().sharedMaterial = glow;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
