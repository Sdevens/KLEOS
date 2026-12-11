using SurvivalGame.Fates;
using SurvivalGame.Menus;
using UnityEngine;

namespace SurvivalGame.DevTools
{
    /// <summary>
    /// F1 panel, THE FATES: play any narrator line, the snip, and check which lines have recordings. A line plays on
    /// this computer at once (cutting off the current one), or, for the host with "send to everyone", on every computer.
    /// "Queue it with the rules" sends it through the normal queue instead (priorities, the 10 s spacing).
    /// </summary>
    public static class DevFatesTools
    {
        private static bool _toEveryone;
        private static bool _useRules;
        private static GUIStyle _lineStyle;

        public static void Draw(bool host)
        {
            FateLine current = FatesVoice.Current;
            GUILayout.Label(current != null ? $"Now: {current.Id} ({current.SpeakerName})   waiting: {FatesVoice.Waiting}"
                : $"Silent   waiting: {FatesVoice.Waiting}");

            GameSettings.Subtitles = GUILayout.Toggle(GameSettings.Subtitles, " Narration subtitles");
            if (host)
            {
                _toEveryone = GUILayout.Toggle(_toEveryone, " Send to everyone (host)");
            }

            _useRules = GUILayout.Toggle(_useRules, " Queue it with the rules (priority, 10 s spacing)");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Snip"))
            {
                FatesVoice.Snip();
            }

            if (GUILayout.Button("Reload script + voices"))
            {
                FatesScript.Reload();
                FatesAudio.Forget();
            }

            GUILayout.EndHorizontal();
            GUILayout.Label("Click a line to hear it (* = recorded):");
            foreach (FateLine line in FatesScript.Lines)
            {
                string mark = FatesAudio.HasAudio(line) ? "* " : string.Empty;
                string label = $"{mark}{line.Id}  [{line.Speaker}]\n{line.Text}";
                if (_lineStyle == null)
                {
                    _lineStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, wordWrap = true, fontSize = 11 };
                }

                if (GUILayout.Button(label, _lineStyle))
                {
                    Play(line, host);
                }
            }
        }

        private static void Play(FateLine line, bool host)
        {
            if (host && _toEveryone && FatesNarrator.Instance != null)
            {
                FatesNarrator.Instance.ServerSayLine(line);
            }
            else if (_useRules)
            {
                FatesVoice.Say(line);
            }
            else
            {
                FatesVoice.PlayNow(line);
            }
        }
    }
}
