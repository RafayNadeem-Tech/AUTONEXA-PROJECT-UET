using Android.App;
using Android.Content.PM;
using Android.OS;
using AutoNexaAndroid.Services;
using Microsoft.Maui;

namespace AutoNexaAndroid
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true,
              ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation
              | ConfigChanges.UiMode | ConfigChanges.ScreenLayout
              | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        protected override void OnCreate(Bundle savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            // System bars follow the SAVED app theme: white bar + dark
            // icons in Light, dark bar + light icons in Dark. (Before:
            // always black bars, so Light looked broken top and bottom.)
            ThemeService.ApplySaved();
        }

        protected override void OnResume()
        {
            base.OnResume();
            ThemeService.ApplySaved();
        }
    }
}
