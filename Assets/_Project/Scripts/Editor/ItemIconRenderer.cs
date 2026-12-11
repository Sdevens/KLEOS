using System.IO;
using SurvivalGame.Combat;
using SurvivalGame.Inventory;
using UnityEditor;
using UnityEngine;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// KLEOS > Art > Render Weapon and Armor Icons. Renders the real gray-box model of an item (tilted so it reads at
    /// 48 px: weapons on the diagonal, armor from the front as a pair) into `Data/Icons/Source~/<Name>.png`, then runs
    /// <see cref="IconStyler"/> so the file in `Data/Icons` gets the house look. The sprite asset and its GUID stay.
    /// </summary>
    public static class ItemIconRenderer
    {
        private const string SourceFolder = "Assets/_Project/Data/Icons/Source~";
        private const string ItemFolder = "Assets/_Project/Data/Items";
        private const int Size = 256;

        // Item asset name -> how it is shown.
        private static readonly string[] Weapons = { "WoodAxe" };
        private static readonly string[] ArmorPairs = { "LeatherLeggings", "LeatherBoots" };

        [MenuItem("KLEOS/Art/Render Weapon and Armor Icons")]
        public static void RunFromMenu()
        {
            Debug.Log(Run());
        }

        public static string Run()
        {
            Directory.CreateDirectory(SourceFolder);
            string log = "";
            foreach (string name in Weapons)
            {
                log += Render(name, false) + "; ";
            }

            foreach (string name in ArmorPairs)
            {
                log += Render(name, true) + "; ";
            }

            return log + IconStyler.Run();
        }

        private static string Render(string assetName, bool pair)
        {
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"{ItemFolder}/{assetName}.asset");
            if (item == null)
            {
                return assetName + " missing";
            }

            // Far above the island, so nothing but the model is in view.
            GameObject stage = new GameObject("Icon Stage");
            stage.transform.position = new Vector3(0f, 4000f, 0f);
            try
            {
                Transform root = new GameObject("Model").transform;
                root.SetParent(stage.transform, false);
                if (pair)
                {
                    foreach (float side in new[] { 1f, -1f })
                    {
                        Transform leg = new GameObject("Leg").transform;
                        leg.SetParent(root, false);
                        leg.localPosition = new Vector3(side * 0.16f, 0f, 0f);
                        foreach (WeaponShapePart part in item.WornShape)
                        {
                            Vector3 position = part.Position;
                            position.x *= side;
                            Vector3 euler = part.Euler;
                            euler.y *= side;
                            euler.z *= side;
                            WeaponModelBuilder.CreatePart(part.Shape, leg, position, Quaternion.Euler(euler),
                                part.Scale == Vector3.zero ? Vector3.one * 0.1f : part.Scale, part.Color);
                        }
                    }
                }
                else
                {
                    WeaponModelBuilder.BuildItem(item, root).SetParent(root, false);
                    // The blade lies along +z: tilt it onto the diagonal, seen from the side.
                    root.localRotation = Quaternion.Euler(-45f, 0f, 0f);
                }

                Bounds bounds = new Bounds();
                bool first = true;
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
                {
                    if (first)
                    {
                        bounds = renderer.bounds;
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                }

                GameObject cameraObject = new GameObject("Icon Camera");
                cameraObject.transform.SetParent(stage.transform, false);
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) * 1.08f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 50f;
                Vector3 view = pair ? new Vector3(0.25f, 0.2f, 1f).normalized : new Vector3(1f, 0.15f, 0.1f).normalized;
                cameraObject.transform.position = bounds.center + view * 10f;
                cameraObject.transform.LookAt(bounds.center);

                GameObject lightObject = new GameObject("Icon Light");
                lightObject.transform.SetParent(stage.transform, false);
                Light light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.1f;
                light.shadows = LightShadows.None;
                lightObject.transform.rotation = Quaternion.LookRotation(-view + new Vector3(-0.3f, -0.6f, 0.2f));

                RenderTexture target = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                Texture2D picture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                picture.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                picture.Apply();
                RenderTexture.active = null;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                File.WriteAllBytes($"{SourceFolder}/{assetName}.png", picture.EncodeToPNG());
                Object.DestroyImmediate(picture);
                return assetName + " ok";
            }
            finally
            {
                Object.DestroyImmediate(stage);
            }
        }
    }
}
