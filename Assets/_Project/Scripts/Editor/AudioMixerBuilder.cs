using System;
using System.IO;
using System.Linq;
using System.Reflection;
using SurvivalGame.Audio;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace SurvivalGame.EditorTools
{
    /// <summary>
    /// KLEOS > Audio > Build Mixer: makes Resources/Audio/KleosMixer.mixer with one group per <see cref="SoundBus"/>
    /// (Music, Ambience, Effects, UI, Voice) under Master, each with its volume exposed as "&lt;Bus&gt;Volume", which
    /// is what <see cref="GameAudio"/> sets from the settings. Unity has no public API for making mixers, so this uses
    /// the editor's own mixer classes by reflection; if that ever fails, the game keeps working without a mixer
    /// (every source then applies its bus volume itself).
    /// </summary>
    public static class AudioMixerBuilder
    {
        public const string AssetPath = "Assets/_Project/Resources/Audio/KleosMixer.mixer";

        [MenuItem("KLEOS/Audio/Build Mixer")]
        public static void BuildMenu()
        {
            Debug.Log("[Audio] " + Build());
        }

        public static string Build()
        {
            const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            Assembly editor = typeof(Editor).Assembly;
            Type controllerType = editor.GetType("UnityEditor.Audio.AudioMixerController");
            Type groupType = editor.GetType("UnityEditor.Audio.AudioMixerGroupController");
            Type pathType = editor.GetType("UnityEditor.Audio.AudioGroupParameterPath");
            Type exposedType = editor.GetType("UnityEditor.Audio.ExposedAudioParameter");
            if (controllerType == null || groupType == null || pathType == null || exposedType == null)
            {
                return "Mixer classes not found in this Unity version; the game uses per-source volumes.";
            }

            Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
            if (AssetDatabase.LoadAssetAtPath<AudioMixer>(AssetPath) != null)
            {
                AssetDatabase.DeleteAsset(AssetPath);
            }

            MethodInfo create = controllerType.GetMethod("CreateMixerControllerAtPath", Any);
            object controller = create.Invoke(null, new object[] { AssetPath });
            object master = controllerType.GetProperty("masterGroup", Any).GetValue(controller);
            MethodInfo newGroup = controllerType.GetMethod("CreateNewGroup", Any);
            MethodInfo addChild = controllerType.GetMethod("AddChildToParent", Any);
            MethodInfo addExposed = controllerType.GetMethod("AddExposedParameter", Any);
            MethodInfo volumeGuid = groupType.GetMethod("GetGUIDForVolume", Any);
            PropertyInfo exposedProperty = controllerType.GetProperty("exposedParameters", Any);
            ConstructorInfo makePath = pathType.GetConstructors(Any).First(c => c.GetParameters().Length == 2);

            foreach (SoundBus bus in Enum.GetValues(typeof(SoundBus)))
            {
                object group = newGroup.Invoke(controller, new object[] { bus.ToString(), false });
                addChild.Invoke(controller, new[] { group, master });
                object guid = volumeGuid.Invoke(group, null);
                addExposed.Invoke(controller, new[] { makePath.Invoke(new[] { group, guid }) });

                // Name the new exposed parameter after the bus.
                Array exposed = (Array)exposedProperty.GetValue(controller);
                FieldInfo guidField = exposedType.GetField("guid", Any);
                FieldInfo nameField = exposedType.GetField("name", Any);
                for (int i = 0; i < exposed.Length; i++)
                {
                    object entry = exposed.GetValue(i);
                    if (guidField.GetValue(entry).Equals(guid))
                    {
                        nameField.SetValue(entry, bus + "Volume");
                        exposed.SetValue(entry, i);
                    }
                }

                exposedProperty.SetValue(controller, exposed);
            }

            EditorUtility.SetDirty((UnityEngine.Object)controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(AssetPath);
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AssetPath);
            if (mixer == null)
            {
                return "The mixer could not be saved.";
            }

            int groups = Enum.GetValues(typeof(SoundBus)).Cast<SoundBus>().Count(b => mixer.FindMatchingGroups(b.ToString()).Length > 0);
            int exposedCount = Enum.GetValues(typeof(SoundBus)).Cast<SoundBus>().Count(b => mixer.GetFloat(b + "Volume", out _));
            return $"Mixer built at {AssetPath}: {groups} groups, {exposedCount} exposed volumes.";
        }
    }
}
