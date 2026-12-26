using AutoNexaAndroid.Pages;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid
{
    // App v4: first screen Login (Buyer Sign Up + Login only, no Admin
    // creation). After login: stable 5-tab shell for every role.
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            ThemeService.ApplySaved();
            ApiClient.SessionExpired += OnSessionExpired;
        }

        protected override Window CreateWindow(IActivationState activationState)
        {
            // Apply again here: in the constructor Application.Current
            // may not be ready, leaving UserAppTheme on System (mixed).
            ThemeService.ApplySaved();
            return new Window(MakeLoginNav());
        }

        // Fresh root after a live theme switch: no cached page keeps
        // stale colours/logo/icons from the previous theme.
        public static void RecreateRootForTheme()
        {
            if (Current?.Windows.Count == 0) return;
            bool inShell = Current.Windows[0].Page is AppShell;
            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (inShell) GoToShell(); else GoToLogin();
            });
        }

        private static NavigationPage MakeLoginNav()
        {
            var nav = new NavigationPage(new LoginPage());
            void ApplyBar()
            {
                var (bar, text) = ThemeService.NavBarColors();
                nav.BarBackgroundColor = bar;
                nav.BarTextColor = text;
            }
            ApplyBar();
            ThemeService.RegisterWeak(nav, ApplyBar);
            return nav;
        }

        private static void SetRoot(Page page)
        {
            if (Current?.Windows.Count > 0)
                Current.Windows[0].Page = page;
        }

        public static void GoToShell() => SetRoot(new AppShell());
        public static void GoToLogin() => SetRoot(MakeLoginNav());

        private async void OnSessionExpired()
        {
            await SessionStore.Clear();
            MainThread.BeginInvokeOnMainThread(GoToLogin);
        }
    }
}
