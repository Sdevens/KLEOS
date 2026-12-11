using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.Placeholders
{
    /// <summary>
    /// Finds the final version of a placeholder, if one has been dropped in. Every replaceable thing has an id in the
    /// placeholder registry (<c>Resources/Placeholders/Registry.txt</c>, window KLEOS > Placeholders) and a fixed place
    /// under <c>Assets/_Project/Resources/Replace/</c>:
    /// <list type="bullet">
    /// <item>sounds and music: <c>Replace/Audio/&lt;id&gt;.wav|.ogg|.mp3</c>, or a folder <c>Replace/Audio/&lt;id&gt;/</c>
    /// holding several variations (one is picked at random each time);</item>
    /// <item>models: <c>Replace/Models/&lt;id&gt;.prefab|.fbx</c>; textures: <c>Replace/Textures/&lt;id&gt;.png</c>;
    /// icons and UI art: <c>Replace/UI/&lt;id&gt;.png</c> (imported as Sprite); fonts: <c>Replace/Fonts/&lt;id&gt;.ttf</c>;
    /// animation controllers: <c>Replace/Animations/&lt;id&gt;.controller</c>.</item>
    /// </list>
    /// Callers ask with the id and use their own stand-in when nothing is there, so a replacement needs no code change.
    /// Every id asked for is remembered (<see cref="Requested"/>) so the QA suite can check each is in the registry.
    /// </summary>
    public static class Replaceable
    {
        public const string Root = "Replace/";
        public const string AudioFolder = "Audio";
        public const string ModelFolder = "Models";
        public const string TextureFolder = "Textures";
        public const string UiFolder = "UI";
        public const string FontFolder = "Fonts";
        public const string AnimationFolder = "Animations";

        private static readonly Dictionary<string, AudioClip[]> ClipCache = new Dictionary<string, AudioClip[]>();
        private static readonly Dictionary<string, Object> AssetCache = new Dictionary<string, Object>();
        private static readonly HashSet<string> Asked = new HashSet<string>();
        private static readonly AudioClip[] NoClips = new AudioClip[0];

        /// <summary>Every id asked for since start-up (for the registry check).</summary>
        public static IReadOnlyCollection<string> Requested => Asked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ClipCache.Clear();
            AssetCache.Clear();
            Asked.Clear();
        }

        /// <summary>The dropped-in recordings for a sound id (several when a folder of variations), or none.</summary>
        public static AudioClip[] Clips(string id)
        {
            Asked.Add(id);
            if (ClipCache.TryGetValue(id, out AudioClip[] clips))
            {
                return clips;
            }

            List<AudioClip> found = new List<AudioClip>();
            string path = Root + AudioFolder + "/" + id;
            AudioClip single = Resources.Load<AudioClip>(path);
            if (single != null)
            {
                found.Add(single);
            }

            foreach (AudioClip variation in Resources.LoadAll<AudioClip>(path))
            {
                if (variation != null && !found.Contains(variation))
                {
                    found.Add(variation);
                }
            }

            clips = found.Count > 0 ? found.ToArray() : NoClips;
            ClipCache[id] = clips;
            return clips;
        }

        public static GameObject Model(string id) => Load<GameObject>(ModelFolder, id);

        public static Texture2D Texture(string id) => Load<Texture2D>(TextureFolder, id);

        public static Sprite Sprite(string id) => Load<Sprite>(UiFolder, id);

        public static Font Font(string id) => Load<Font>(FontFolder, id);

        public static RuntimeAnimatorController Animator(string id) => Load<RuntimeAnimatorController>(AnimationFolder, id);

        /// <summary>True when a final version of this id has been dropped in (any kind).</summary>
        public static bool IsReplaced(string id)
        {
            return Clips(id).Length > 0 || Model(id) != null || Texture(id) != null || Sprite(id) != null ||
                   Font(id) != null || Animator(id) != null;
        }

        /// <summary>Notes an id as used without loading anything (for things replaced by other systems).</summary>
        public static void Note(string id)
        {
            Asked.Add(id);
        }

        private static T Load<T>(string folder, string id) where T : Object
        {
            Asked.Add(id);
            string key = folder + "/" + id + "|" + typeof(T).Name;
            if (AssetCache.TryGetValue(key, out Object cached))
            {
                return cached as T;
            }

            T asset = Resources.Load<T>(Root + folder + "/" + id);
            AssetCache[key] = asset;
            return asset;
        }
    }
}
