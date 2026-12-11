using System;
using System.Collections.Generic;
using SurvivalGame.Graphics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// What the player has chosen in the settings screen: video, audio, controls, HUD and accessibility.
    /// Saved between sessions and applied as soon as the game starts. Gameplay tuning (aim sway and
    /// the like) is deliberately not here: it stays a developer-only Inspector value.
    /// </summary>
    public static class GameSettings
    {
        private const string SaveKey = "kleos.settings.v1";
        private const string BindingsKey = "kleos.bindings.v1";
        private const string ActionsPath = "InputSystem_Actions";

        [Serializable]
        private class Data
        {
            public int ResolutionWidth;
            public int ResolutionHeight;
            public int DisplayMode = 1; // 0 fullscreen, 1 borderless, 2 windowed
            public int GraphicsPreset = -1; // -1 = not chosen yet: picked from the hardware on first start
            public int Shadows = -1; // -1 = follow the preset (same for the next four)
            public int Grass = -1;
            public int RenderScale = -1;
            public int AntiAliasing = -1;
            public int PostEffects = -1;
            public int FrameCap = 0; // 0 = unlimited
            public bool VSync = true;

            public float Master = 1f;
            public float Music = 0.8f;
            public float Effects = 1f;
            public float Voice = 1f;
            public float Ambience = 0.8f;
            public float UiVolume = 0.8f;

            public float LookSensitivity = 1f;
            public float AimSensitivity = 0.5f;
            public float LookAngle = 1f;
            public bool InvertY;

            public bool HealthBars = true;
            public bool Minimap = true;
            public bool Crosshair = true;
            public bool DamageNumbers = true;
            public bool Prompts = true;

            public float UiScale = 1f;
            public bool Colorblind;
            public bool Subtitles = true;

            public string ProfileName = "Hero";
            public int Matches;
            public int Wins;
            public int Kills;
            public int DeepestTrial;
        }

        private static Data _data = new Data();
        private static bool _loaded;
        private static InputActionAsset _actions;

        /// <summary>Raised whenever anything changes, so open screens can follow.</summary>
        public static event Action Changed;

        // ----- Video -----
        public static int ResolutionWidth { get => Load().ResolutionWidth; set => Set(ref Load().ResolutionWidth, value); }
        public static int ResolutionHeight { get => Load().ResolutionHeight; set => Set(ref Load().ResolutionHeight, value); }
        public static int DisplayMode { get => Load().DisplayMode; set => Set(ref Load().DisplayMode, value); }
        /// <summary>Graphics preset (GraphicsQuality.Low..Ultra). Choosing one clears the individual choices.</summary>
        public static int GraphicsPreset
        {
            get => Load().GraphicsPreset;
            set
            {
                Data d = Load();
                d.Shadows = d.Grass = d.RenderScale = d.AntiAliasing = d.PostEffects = -1;
                d.GraphicsPreset = -2; // forces the change through Set
                Set(ref d.GraphicsPreset, value);
            }
        }

        /// <summary>True when an individual graphics option differs from the preset.</summary>
        public static bool GraphicsCustom
        {
            get
            {
                Data d = Load();
                return d.Shadows >= 0 || d.Grass >= 0 || d.RenderScale > 0 || d.AntiAliasing >= 0 || d.PostEffects >= 0;
            }
        }

        public static GraphicsQuality.Options GraphicsOptions
        {
            get
            {
                Data d = Load();
                return GraphicsQuality.Resolve(d.GraphicsPreset, d.Shadows, d.Grass, d.RenderScale, d.AntiAliasing, d.PostEffects);
            }
        }

        public static int Shadows { get => GraphicsOptions.Shadows; set => Set(ref Load().Shadows, value); }
        public static int Grass { get => GraphicsOptions.Grass; set => Set(ref Load().Grass, value); }
        public static int RenderScale { get => GraphicsOptions.RenderScale; set => Set(ref Load().RenderScale, value); }
        public static int AntiAliasing { get => GraphicsOptions.AntiAliasing; set => Set(ref Load().AntiAliasing, value); }
        public static bool PostEffects { get => GraphicsOptions.PostEffects; set => Set(ref Load().PostEffects, value ? 1 : 0); }
        public static int FrameCap { get => Load().FrameCap; set => Set(ref Load().FrameCap, value); }
        public static bool VSync { get => Load().VSync; set => Set(ref Load().VSync, value); }

        // ----- Audio -----
        public static float Master { get => Load().Master; set => Set(ref Load().Master, value); }
        public static float Music { get => Load().Music; set => Set(ref Load().Music, value); }
        public static float Effects { get => Load().Effects; set => Set(ref Load().Effects, value); }
        public static float Voice { get => Load().Voice; set => Set(ref Load().Voice, value); }
        public static float Ambience { get => Load().Ambience; set => Set(ref Load().Ambience, value); }
        public static float UiVolume { get => Load().UiVolume; set => Set(ref Load().UiVolume, value); }

        // ----- Controls -----
        public static float LookSensitivity { get => Load().LookSensitivity; set => Set(ref Load().LookSensitivity, value); }
        public static float AimSensitivity { get => Load().AimSensitivity; set => Set(ref Load().AimSensitivity, value); }
        /// <summary>How much of the camera's up and down range can be used (0.5 to 1).</summary>
        public static float LookAngle { get => Load().LookAngle; set => Set(ref Load().LookAngle, value); }
        public static bool InvertY { get => Load().InvertY; set => Set(ref Load().InvertY, value); }

        // ----- Gameplay HUD -----
        public static bool ShowHealthBars { get => Load().HealthBars; set => Set(ref Load().HealthBars, value); }
        public static bool ShowMinimap { get => Load().Minimap; set => Set(ref Load().Minimap, value); }
        public static bool ShowCrosshair { get => Load().Crosshair; set => Set(ref Load().Crosshair, value); }
        public static bool ShowDamageNumbers { get => Load().DamageNumbers; set => Set(ref Load().DamageNumbers, value); }
        public static bool ShowPrompts { get => Load().Prompts; set => Set(ref Load().Prompts, value); }

        // ----- Accessibility -----
        public static float UiScale { get => Load().UiScale; set => Set(ref Load().UiScale, value); }
        public static bool Colorblind { get => Load().Colorblind; set => Set(ref Load().Colorblind, value); }
        public static bool Subtitles { get => Load().Subtitles; set => Set(ref Load().Subtitles, value); }

        // ----- Profile (placeholder) -----
        public static string ProfileName { get => Load().ProfileName; set { Load().ProfileName = value; Save(); } }
        public static int Matches => Load().Matches;
        public static int Wins => Load().Wins;
        public static int TotalKills => Load().Kills;
        public static int DeepestTrial => Load().DeepestTrial;

        /// <summary>The input asset the game reads its keys from (also used by the rebind screen).</summary>
        public static InputActionAsset Actions
        {
            get
            {
                if (_actions == null)
                {
                    _actions = Resources.Load<InputActionAsset>(ActionsPath);
                }

                return _actions;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = false;
            _actions = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyAtStart()
        {
            LoadBindings();
            Apply();
        }

        private static Data Load()
        {
            if (!_loaded)
            {
                _loaded = true;
                string json = PlayerPrefs.GetString(SaveKey, string.Empty);
                _data = new Data();
                if (json.Length > 0)
                {
                    JsonUtility.FromJsonOverwrite(json, _data);
                }

                if (_data.GraphicsPreset < 0)
                {
                    _data.GraphicsPreset = GraphicsQuality.DetectPreset();
                    Save();
                }

                if (_data.ResolutionWidth <= 0)
                {
                    _data.ResolutionWidth = Screen.width;
                    _data.ResolutionHeight = Screen.height;
                }
            }

            return _data;
        }

        private static void Set<T>(ref T field, T value)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return;
            }

            field = value;
            Apply();
            Save();
            Changed?.Invoke();
        }

        private static void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(_data));
            PlayerPrefs.Save();
        }

        /// <summary>Puts the video and audio choices into effect.</summary>
        public static void Apply()
        {
            Data d = Load();
            AudioListener.volume = Mathf.Clamp01(d.Master);

            // The desktop quality level (the last) is the base; the presets adjust a run-time copy of its URP asset.
            int pc = QualitySettings.names.Length - 1;
            if (QualitySettings.GetQualityLevel() != pc)
            {
                QualitySettings.SetQualityLevel(pc, true);
            }

            GraphicsQuality.Apply(d.GraphicsPreset, GraphicsOptions);

            QualitySettings.vSyncCount = d.VSync ? 1 : 0;
            Application.targetFrameRate = d.FrameCap > 0 ? d.FrameCap : -1;

            FullScreenMode mode = d.DisplayMode == 0 ? FullScreenMode.ExclusiveFullScreen
                : d.DisplayMode == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.fullScreenMode != mode || Screen.width != d.ResolutionWidth || Screen.height != d.ResolutionHeight)
            {
                Screen.SetResolution(d.ResolutionWidth, d.ResolutionHeight, mode);
            }
        }

        /// <summary>Sets every value of one tab back to its default.</summary>
        public static void ResetTab(string tab)
        {
            Data d = Load();
            Data fresh = new Data();
            switch (tab)
            {
                case "video":
                    d.DisplayMode = fresh.DisplayMode;
                    d.FrameCap = fresh.FrameCap;
                    d.VSync = fresh.VSync;
                    d.GraphicsPreset = GraphicsQuality.DetectPreset();
                    d.Shadows = d.Grass = d.RenderScale = d.AntiAliasing = d.PostEffects = -1;
                    break;
                case "audio":
                    d.Master = fresh.Master;
                    d.Music = fresh.Music;
                    d.Effects = fresh.Effects;
                    d.Voice = fresh.Voice;
                    d.Ambience = fresh.Ambience;
                    d.UiVolume = fresh.UiVolume;
                    break;
                case "controls":
                    d.LookSensitivity = fresh.LookSensitivity;
                    d.AimSensitivity = fresh.AimSensitivity;
                    d.LookAngle = fresh.LookAngle;
                    d.InvertY = fresh.InvertY;
                    ResetBindings();
                    break;
                case "gameplay":
                    d.HealthBars = fresh.HealthBars;
                    d.Minimap = fresh.Minimap;
                    d.Crosshair = fresh.Crosshair;
                    d.DamageNumbers = fresh.DamageNumbers;
                    d.Prompts = fresh.Prompts;
                    break;
                case "access":
                    d.UiScale = fresh.UiScale;
                    d.Colorblind = fresh.Colorblind;
                    d.Subtitles = fresh.Subtitles;
                    break;
            }

            Apply();
            Save();
            Changed?.Invoke();
        }

        // ----- Career numbers for the profile screen -----

        public static void RecordMatch(bool won, int kills, int trialReached)
        {
            Data d = Load();
            d.Matches++;
            d.Kills += kills;
            d.DeepestTrial = Mathf.Max(d.DeepestTrial, trialReached);
            if (won)
            {
                d.Wins++;
            }

            Save();
        }

        // ----- Key bindings -----

        public static void LoadBindings()
        {
            InputActionAsset asset = Actions;
            string json = PlayerPrefs.GetString(BindingsKey, string.Empty);
            if (asset != null && json.Length > 0)
            {
                asset.LoadBindingOverridesFromJson(json);
            }
        }

        public static void SaveBindings()
        {
            if (Actions != null)
            {
                PlayerPrefs.SetString(BindingsKey, Actions.SaveBindingOverridesAsJson());
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static void ResetBindings()
        {
            if (Actions != null)
            {
                Actions.RemoveAllBindingOverrides();
                PlayerPrefs.DeleteKey(BindingsKey);
            }
        }

        /// <summary>Distinct screen sizes, largest last.</summary>
        public static List<Vector2Int> Resolutions()
        {
            List<Vector2Int> list = new List<Vector2Int>();
            foreach (Resolution resolution in Screen.resolutions)
            {
                Vector2Int size = new Vector2Int(resolution.width, resolution.height);
                if (size.x >= 800 && !list.Contains(size))
                {
                    list.Add(size);
                }
            }

            Vector2Int current = new Vector2Int(Load().ResolutionWidth, Load().ResolutionHeight);
            if (!list.Contains(current))
            {
                list.Add(current);
            }

            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }
    }
}
