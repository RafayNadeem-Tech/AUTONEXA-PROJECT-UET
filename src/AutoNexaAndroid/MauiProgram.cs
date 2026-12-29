using System.Runtime.CompilerServices;
using AutoNexaAndroid.Services;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Hosting;

namespace AutoNexaAndroid
{
    // MauiProgram: starts the Android app. Backend address is in
    // Services/ApiSettings.cs - that is the only setting to change.
    // Motion hooks are registered once here so every screen gets the same
    // press feedback / entrance / progress / shimmer without page code.
    // All effects are opacity/transform only and respect Reduced Motion.
    public static class MauiProgram
    {
        private static readonly ConditionalWeakTable<object, object> Seen = new();

        public static MauiApp CreateMauiApp()
        {
            MauiAppBuilder builder = MauiApp.CreateBuilder();
            builder.UseMauiApp<App>();
            RegisterMotion();
            return builder.Build();
        }

        private static bool FirstTime(object view)
        {
            if (Seen.TryGetValue(view, out _)) return false;
            Seen.Add(view, new object());
            return true;
        }

        private static void RegisterMotion()
        {
            // Tap press feedback on every button: quick 0.97 scale.
            ButtonHandler.Mapper.AppendToMapping("AutoNexaPress", (handler, view) =>
            {
                if (view is not Button button || !FirstTime(button)) return;
                button.Pressed += async (_, _) =>
                {
                    if (!Motion.ReducedMotion)
                        await button.ScaleToAsync(0.97, 90, Easing.CubicOut);
                };
                button.Released += async (_, _) =>
                {
                    if (!Motion.ReducedMotion)
                        await button.ScaleToAsync(1, 120, Easing.CubicOut);
                };
            });

            // Page transition: fade + rise on appearing.
            PageHandler.Mapper.AppendToMapping("AutoNexaPageIn", (handler, view) =>
            {
                if (view is not ContentPage page || !FirstTime(page)) return;
                page.Appearing += (_, _) => { ThemeService.ForcePage(page); Motion.PageIn(page); };
                ThemeService.RegisterWeak(page, () => ThemeService.ForcePage(page));
            });

            // Card entrance: only borders marked autonexa-card, first load
            // only so recycled CollectionView cells never re-animate.
            BorderHandler.Mapper.AppendToMapping("AutoNexaCardIn", (handler, view) =>
            {
                if (view is not Border border ||
                    border.AutomationId != "autonexa-card" ||
                    !FirstTime(border)) return;
                border.Loaded += (_, _) => Motion.CardIn(border);
            });

            // Progress bars animate to their real bound value.
            ProgressBarHandler.Mapper.AppendToMapping("AutoNexaProgress", (handler, view) =>
            {
                if (view is not ProgressBar bar || !FirstTime(bar)) return;
                bar.Loaded += (_, _) => Motion.ProgressIn(bar);
            });
        }
    }
}
