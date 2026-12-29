using System.Runtime.CompilerServices;
using Microsoft.Maui;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Storage;

namespace AutoNexaAndroid.Services;

public static class ThemeService
{
    public const string Light = "Light";
    public const string Dark = "Dark";
    private const string Key = "autonexa_theme_v2_white_golden";
    public static string Current => Preferences.Get(Key, Light) == Dark ? Dark : Light;
    public static bool IsDark => Current == Dark;
    private static readonly ConditionalWeakTable<object, Action> Callbacks = new();
    private static readonly List<WeakReference<object>> Owners = new();
    private static readonly object Gate = new();
    public static void RegisterWeak(object owner, Action refresh)
    {
        if (owner == null || refresh == null) return;
        lock (Gate) { if (Callbacks.TryGetValue(owner, out _)) return; Callbacks.Add(owner, refresh); Owners.Add(new WeakReference<object>(owner)); }
    }
    private static void RaiseChanged()
    {
        List<Action> actions = new();
        lock (Gate) { for (int i = Owners.Count - 1; i >= 0; i--) { if (Owners[i].TryGetTarget(out object owner) && Callbacks.TryGetValue(owner, out Action action)) actions.Add(action); else Owners.RemoveAt(i); } }
        foreach (Action action in actions) { try { action(); } catch { } }
    }
    public static void ApplySaved() => Apply(Current);
    public static void Apply(string choice, bool recreateRoot = false)
    {
        string safe = choice == Dark ? Dark : Light;
        bool changed = Current != safe;
        Preferences.Set(Key, safe);
        if (Application.Current == null) return;
        Application.Current.UserAppTheme = safe == Dark ? AppTheme.Dark : AppTheme.Light;
        ApplyAndroidChrome(safe == Dark);
        RaiseChanged();
        if (recreateRoot && changed)
        {
            // Crash fix 25 Dec: recreating root inside Picker SelectedIndexChanged
            // disconnects Picker handler while Android dialog click still runs
            // (PlatformView cannot be null). Wait for dialog to close first.
            _ = Task.Run(async () => { await Task.Delay(450); MainThread.BeginInvokeOnMainThread(App.RecreateRootForTheme); });
        }
    }
    public static Color PageBackground() => IsDark ? Color.FromArgb("#0D0E12") : Color.FromArgb("#FBF9F4");
    public static void ForcePage(ContentPage page)
    {
        if (page == null) return;
        page.BackgroundColor = PageBackground();
        if (page.Parent is NavigationPage nav) { var (bar, text) = NavBarColors(); nav.BarBackgroundColor = bar; nav.BarTextColor = text; }
        ApplyAndroidChrome(IsDark);
    }
    public static (Color Bar, Color Text) NavBarColors() => IsDark ? (Color.FromArgb("#1D1D20"), Color.FromArgb("#FAF9F7")) : (Color.FromArgb("#FFFFFF"), Color.FromArgb("#111111"));
    public static void ApplyAndroidChrome(bool dark)
    {
#if ANDROID
        try
        {
            AndroidX.AppCompat.App.AppCompatDelegate.DefaultNightMode = dark ? AndroidX.AppCompat.App.AppCompatDelegate.ModeNightYes : AndroidX.AppCompat.App.AppCompatDelegate.ModeNightNo;
            var activity = Platform.CurrentActivity; var window = activity?.Window; if (window == null) return;
            var bar = Android.Graphics.Color.ParseColor(dark ? "#1D1D20" : "#FFFFFF");
            if (!OperatingSystem.IsAndroidVersionAtLeast(35))
            {
                window.SetStatusBarColor(bar);
                window.SetNavigationBarColor(bar);
            }
            var controller = AndroidX.Core.View.WindowCompat.GetInsetsController(window, window.DecorView);
            if (controller != null) { controller.AppearanceLightStatusBars = !dark; controller.AppearanceLightNavigationBars = !dark; }
        } catch { }
#endif
    }
}
