using System;
using System.Collections;
using SurvivalGame.Menus;
using SurvivalGame.UI;
using UnityEngine;

namespace SurvivalGame.DevTools.QA
{
    /// <summary>Menus with no game running: the title screen and every screen it opens, and settings that persist.</summary>
    public static class QaMenusStage
    {
        public static IEnumerator Run(QaContext c)
        {
            yield return QaGame.ToTitle(c);
            if (!c.Check("Title screen is up", QaGame.OnTitle, $"top screen: {QaGame.Menus?.Top?.GetType().Name}"))
            {
                yield break;
            }

            yield return c.WaitReal(1.5f);
            yield return c.Shot("title");

            yield return Open<PlayScreen>(c, "play menu");
            yield return Open<SettingsScreen>(c, "settings");
            yield return Open<ProfileScreen>(c, "profile");
            yield return Open<CreditsScreen>(c, "credits");
            c.Check("Back returns to the title", QaGame.Menus.Top is MainMenuScreen, $"top: {QaGame.Menus.Top?.GetType().Name}");

            // Settings are saved and read back.
            float before = GameSettings.LookSensitivity;
            float trial = Mathf.Approximately(before, 1.37f) ? 1.21f : 1.37f;
            GameSettings.LookSensitivity = trial;
            float read = GameSettings.LookSensitivity;
            GameSettings.LookSensitivity = before;
            c.Check("A changed setting is kept", Mathf.Approximately(read, trial), $"wrote {trial}, read {read}");

            // HUD zones (1920 x 1080 frame): the banner shares rows with the toasts and the minimap column.
            float bannerLeft = HudLayout.Reference.x * 0.5f - HudLayout.BannerSize.x * 0.5f;
            float bannerRight = HudLayout.Reference.x * 0.5f + HudLayout.BannerSize.x * 0.5f;
            float toastRight = Mathf.Max(HudLayout.ToastStart.x + HudLayout.ToastSize.x, HudLayout.RightMargin + HudLayout.MinimapSize);
            float columnLeft = HudLayout.Reference.x - HudLayout.RightMargin - HudLayout.TrackerWidth;
            c.Check("HUD banner clears the toasts and the minimap column", bannerLeft > toastRight && bannerRight < columnLeft,
                $"banner x {bannerLeft:0} to {bannerRight:0}, toasts end {toastRight:0}, column starts {columnLeft:0}");

            c.Human("Title screen look", "The circling island shot, KLEOS title and buttons look right; hover and keyboard/controller selection feel responsive.");
        }

        private static IEnumerator Open<T>(QaContext c, string name) where T : MenuScreen
        {
            T screen = null;
            Exception failure = null;
            try
            {
                screen = QaGame.Menus.Push<T>();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            if (!c.Check($"Opens: {name}", screen != null && failure == null && QaGame.Menus.Top == screen, failure?.Message ?? string.Empty))
            {
                yield break;
            }

            yield return c.WaitReal(0.6f);
            yield return c.Shot(name.Replace(' ', '_'));
            QaGame.Menus.Pop();
            yield return c.WaitReal(0.3f);
        }
    }
}
