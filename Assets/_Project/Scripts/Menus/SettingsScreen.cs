using System.Collections.Generic;
using SurvivalGame.Graphics;
using UnityEngine;
using UnityEngine.UI;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// Video, audio, controls, gameplay (HUD) and accessibility. The same screen is used from the main menu
    /// and from the in-match menu. Every change is applied and saved straight away.
    /// </summary>
    public class SettingsScreen : MenuScreen
    {
        private static readonly int[] FrameCaps = { 0, 30, 60, 90, 120, 144, 165, 240 };
        private static readonly float[] UiScales = { 0.8f, 0.9f, 1f, 1.1f, 1.25f, 1.5f };

        private readonly List<ScrollList> _tabs = new List<ScrollList>();
        private readonly List<Button> _tabButtons = new List<Button>();
        private readonly List<CycleControl> _cycles = new List<CycleControl>();
        private readonly string[] _tabIds = { "video", "audio", "controls", "gameplay", "access" };
        private int _tab;
        private Text _message;
        private List<Vector2Int> _resolutions;

        protected override void Build(RectTransform root)
        {
            Backdrop(root, 0.65f);
            RectTransform content = UiKit.Window(root, Loc.T("set.title"), new Vector2(1260f, 920f), out Image _);

            RectTransform tabRow = UiKit.Row(content, "Tabs", 8f, 58f);
            string[] names = { "set.tab.video", "set.tab.audio", "set.tab.controls", "set.tab.gameplay", "set.tab.access" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                Button button = UiKit.MakeButton(tabRow, Loc.T(names[i]), () => SelectTab(index), 232f, 56f, 24);
                _tabButtons.Add(button);
            }

            First = _tabButtons[0];

            _resolutions = GameSettings.Resolutions();
            _tabs.Add(BuildVideo(content));
            _tabs.Add(BuildAudio(content));
            _tabs.Add(BuildControls(content));
            _tabs.Add(BuildGameplay(content));
            _tabs.Add(BuildAccess(content));

            _message = UiKit.Label(content, string.Empty, 24, FontStyle.Bold, UiKit.Muted, TextAnchor.MiddleCenter);
            UiKit.SetSize(_message, -1f, 36f);

            RectTransform bottom = UiKit.Row(content, "Bottom", 20f, 60f);
            UiKit.MakeButton(bottom, Loc.T("set.reset"), ResetTab, 300f, 58f, 26);
            UiKit.MakeButton(bottom, Loc.T("set.back"), () => MenuManager.Instance.Pop(), 300f, 58f, 26);

            SelectTab(0);
        }

        public override void OnShown()
        {
            _message.text = string.Empty;
            RefreshAll();
        }

        private void RefreshAll()
        {
            foreach (CycleControl cycle in _cycles)
            {
                cycle.Refresh();
            }

            KeybindRow.RefreshAll();
        }

        private void SelectTab(int index)
        {
            _tab = index;
            for (int i = 0; i < _tabs.Count; i++)
            {
                _tabs[i].gameObject.SetActive(i == index);
                _tabButtons[i].GetComponent<Image>().color = i == index ? new Color(0.55f, 0.42f, 0.12f, 1f) : UiKit.ButtonColor;
            }
        }

        private void ResetTab()
        {
            GameSettings.ResetTab(_tabIds[_tab]);
            _message.text = string.Empty;
            RefreshAll();
            // Sliders and their readouts follow the saved values.
            RebuildTab(_tab);
        }

        private void RebuildTab(int index)
        {
            Transform parent = _tabs[index].transform.parent;
            int sibling = _tabs[index].transform.GetSiblingIndex();
            Destroy(_tabs[index].gameObject);
            _cycles.RemoveAll(c => c == null);
            ScrollList fresh = index switch
            {
                0 => BuildVideo(parent),
                1 => BuildAudio(parent),
                2 => BuildControls(parent),
                3 => BuildGameplay(parent),
                _ => BuildAccess(parent),
            };
            fresh.transform.SetSiblingIndex(sibling);
            _tabs[index] = fresh;
            SelectTab(index);
        }

        private static string[] LevelNames()
        {
            return new[] { Loc.T("gfx.off"), Loc.T("gfx.low"), Loc.T("gfx.medium"), Loc.T("gfx.high"), Loc.T("gfx.ultra") };
        }

        private CycleControl Track(CycleControl cycle)
        {
            _cycles.Add(cycle);
            return cycle;
        }

        private static ScrollList NewTab(Transform parent)
        {
            ScrollList list = ScrollList.Create(parent, 600f);
            list.gameObject.SetActive(false);
            return list;
        }

        // ---------- Tabs ----------

        private ScrollList BuildVideo(Transform parent)
        {
            ScrollList tab = NewTab(parent);
            Transform c = tab.Content;

            Track(UiKit.CycleRow(c, Loc.T("set.resolution"),
                () => _resolutions.ConvertAll(r => r.x + " x " + r.y).ToArray(),
                () => Mathf.Max(0, _resolutions.FindIndex(r => r.x == GameSettings.ResolutionWidth && r.y == GameSettings.ResolutionHeight)),
                i =>
                {
                    GameSettings.ResolutionWidth = _resolutions[i].x;
                    GameSettings.ResolutionHeight = _resolutions[i].y;
                    GameSettings.Apply();
                }));
            Track(UiKit.CycleRow(c, Loc.T("set.fullscreen"),
                () => new[] { Loc.T("set.fs.fullscreen"), Loc.T("set.fs.borderless"), Loc.T("set.fs.windowed") },
                () => GameSettings.DisplayMode, i => GameSettings.DisplayMode = i));
            // Graphics: a preset (picked from the hardware on first start), then each option on its own. Changing an
            // option marks the preset as custom; choosing a preset again sets every option back to it.
            Track(UiKit.CycleRow(c, Loc.T("set.quality"),
                () =>
                {
                    string[] names = System.Array.ConvertAll(GraphicsQuality.PresetKeys, Loc.T);
                    if (GameSettings.GraphicsCustom)
                    {
                        names[GameSettings.GraphicsPreset] += " (" + Loc.T("gfx.custom") + ")";
                    }

                    return names;
                },
                () => GameSettings.GraphicsPreset,
                i =>
                {
                    GameSettings.GraphicsPreset = i;
                    RefreshAll();
                }));
            Track(UiKit.CycleRow(c, Loc.T("set.shadows"), LevelNames, () => GameSettings.Shadows, i =>
            {
                GameSettings.Shadows = i;
                RefreshAll();
            }));
            Track(UiKit.CycleRow(c, Loc.T("set.grass"), LevelNames, () => GameSettings.Grass, i =>
            {
                GameSettings.Grass = i;
                RefreshAll();
            }));
            Track(UiKit.CycleRow(c, Loc.T("set.renderscale"),
                () => System.Array.ConvertAll(GraphicsQuality.RenderScales, v => v + "%"),
                () => Mathf.Max(0, System.Array.IndexOf(GraphicsQuality.RenderScales, GameSettings.RenderScale)),
                i =>
                {
                    GameSettings.RenderScale = GraphicsQuality.RenderScales[i];
                    RefreshAll();
                }));
            Track(UiKit.CycleRow(c, Loc.T("set.aa"),
                () => new[] { Loc.T("gfx.off"), "FXAA", "SMAA", "MSAA 4x" },
                () => GameSettings.AntiAliasing,
                i =>
                {
                    GameSettings.AntiAliasing = i;
                    RefreshAll();
                }));
            Track(UiKit.ToggleRow(c, Loc.T("set.bloom"), () => GameSettings.PostEffects, v =>
            {
                GameSettings.PostEffects = v;
                RefreshAll();
            }));
            Track(UiKit.CycleRow(c, Loc.T("set.fpscap"),
                () => System.Array.ConvertAll(FrameCaps, f => f == 0 ? Loc.T("set.unlimited") : f.ToString()),
                () => Mathf.Max(0, System.Array.IndexOf(FrameCaps, GameSettings.FrameCap)),
                i => GameSettings.FrameCap = FrameCaps[i]));
            Track(UiKit.ToggleRow(c, Loc.T("set.vsync"), () => GameSettings.VSync, v => GameSettings.VSync = v));
            return tab;
        }

        private ScrollList BuildAudio(Transform parent)
        {
            ScrollList tab = NewTab(parent);
            Transform c = tab.Content;
            UiKit.PercentSlider(c, Loc.T("set.master"), GameSettings.Master, v => GameSettings.Master = v);
            UiKit.PercentSlider(c, Loc.T("set.music"), GameSettings.Music, v => GameSettings.Music = v);
            UiKit.PercentSlider(c, Loc.T("set.effects"), GameSettings.Effects, v => GameSettings.Effects = v);
            UiKit.PercentSlider(c, Loc.T("set.ambience"), GameSettings.Ambience, v => GameSettings.Ambience = v);
            UiKit.PercentSlider(c, Loc.T("set.uivolume"), GameSettings.UiVolume, v => GameSettings.UiVolume = v);
            UiKit.PercentSlider(c, Loc.T("set.voice"), GameSettings.Voice, v => GameSettings.Voice = v);
            return tab;
        }

        private ScrollList BuildControls(Transform parent)
        {
            ScrollList tab = NewTab(parent);
            Transform c = tab.Content;
            UiKit.ValueSlider(c, Loc.T("set.sens"), 0.2f, 3f, GameSettings.LookSensitivity, v => v.ToString("0.00") + "x",
                v => GameSettings.LookSensitivity = v);
            UiKit.ValueSlider(c, Loc.T("set.adssens"), 0.1f, 1f, GameSettings.AimSensitivity,
                v => Mathf.RoundToInt(v * 100f) + "%", v => GameSettings.AimSensitivity = v);
            UiKit.ValueSlider(c, Loc.T("set.freelook"), 0.5f, 1f, GameSettings.LookAngle,
                v => Mathf.RoundToInt(v * 100f) + "%", v => GameSettings.LookAngle = v);
            Track(UiKit.ToggleRow(c, Loc.T("set.invert"), () => GameSettings.InvertY, v => GameSettings.InvertY = v));
            UiKit.Spacer(c, 8f);

            Text hint = UiKit.Label(c, Loc.T("set.rebind.hint"), 22, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.SetSize(hint, -1f, 36f);
            KeybindRow.BuildAll(c, _message);
            return tab;
        }

        private ScrollList BuildGameplay(Transform parent)
        {
            ScrollList tab = NewTab(parent);
            Transform c = tab.Content;
            Track(UiKit.ToggleRow(c, Loc.T("set.hud.health"), () => GameSettings.ShowHealthBars, v => GameSettings.ShowHealthBars = v));
            Track(UiKit.ToggleRow(c, Loc.T("set.hud.minimap"), () => GameSettings.ShowMinimap, v => GameSettings.ShowMinimap = v));
            Track(UiKit.ToggleRow(c, Loc.T("set.hud.crosshair"), () => GameSettings.ShowCrosshair, v => GameSettings.ShowCrosshair = v));
            Track(UiKit.ToggleRow(c, Loc.T("set.hud.damage"), () => GameSettings.ShowDamageNumbers, v => GameSettings.ShowDamageNumbers = v));
            Track(UiKit.ToggleRow(c, Loc.T("set.hud.prompts"), () => GameSettings.ShowPrompts, v => GameSettings.ShowPrompts = v));
            return tab;
        }

        private ScrollList BuildAccess(Transform parent)
        {
            ScrollList tab = NewTab(parent);
            Transform c = tab.Content;
            Track(UiKit.CycleRow(c, Loc.T("set.uiscale"),
                () => System.Array.ConvertAll(UiScales, s => Mathf.RoundToInt(s * 100f) + "%"),
                () => NearestScale(GameSettings.UiScale), i => GameSettings.UiScale = UiScales[i]));
            Track(UiKit.ToggleRow(c, Loc.T("set.colorblind"), () => GameSettings.Colorblind, v => GameSettings.Colorblind = v));
            Text hint = UiKit.Label(c, Loc.T("set.colorblind.hint"), 22, FontStyle.Italic, UiKit.Muted, TextAnchor.MiddleLeft);
            UiKit.SetSize(hint, -1f, 40f);
            Track(UiKit.ToggleRow(c, Loc.T("set.subtitles"), () => GameSettings.Subtitles, v => GameSettings.Subtitles = v));
            return tab;
        }

        private static int NearestScale(float scale)
        {
            int best = 0;
            for (int i = 1; i < UiScales.Length; i++)
            {
                if (Mathf.Abs(UiScales[i] - scale) < Mathf.Abs(UiScales[best] - scale))
                {
                    best = i;
                }
            }

            return best;
        }
    }
}
