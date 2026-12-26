using AutoNexaAndroid.Models;
using AutoNexaAndroid.Pages;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace AutoNexaAndroid
{
    // Stable 5 tabs for EVERY role: Deals, Cars, Bookings, Alerts, Profile.
    // Bookings never disappears. Admin/Dealer live inside Profile hub.
    // Alerts tab title carries unread count, e.g. "Alerts (3)".
    public partial class AppShell : Shell
    {
        private ShellContent alertsTab;
        private static AppShell current;
        private readonly List<(ShellContent Tab, string Icon)> tabs = new();

        public AppShell()
        {
            InitializeComponent();
            current = this;
            FlowDirection = LanguageService.IsUrdu
                ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            var tabBar = new TabBar();
            AddTab(tabBar, LanguageService.T("Deals"), "icon_deals", typeof(DealsPage));
            AddTab(tabBar, LanguageService.T("Cars"), "icon_cars", typeof(CarsPage));
            AddTab(tabBar, LanguageService.T("Bookings"), "icon_bookings", typeof(MyBookingsPage));
            alertsTab = AddTab(tabBar, LanguageService.T("Alerts"), "icon_alerts", typeof(NotificationsPage));
            AddTab(tabBar, LanguageService.T("Profile"), "icon_profile", typeof(ProfilePage));
            Items.Add(tabBar);
            ApplyShellTheme();
            // Android Shell tab-bar colours set only in XAML AppThemeBinding
            // do not reliably refresh live; re-apply in code on switch.
            ThemeService.RegisterWeak(this, ApplyShellTheme);
            _ = RefreshUnreadAsync();
        }

        private ShellContent AddTab(TabBar bar, string title, string icon, System.Type pageType)
        {
            var tab = new ShellContent
            {
                Title = title,
                Route = pageType.Name,
                ContentTemplate = new DataTemplate(pageType)
            };
            tabs.Add((tab, icon));
            bar.Items.Add(tab);
            return tab;
        }

        private void ApplyShellTheme()
        {
            bool dark = ThemeService.IsDark;
            Color surface = Color.FromArgb(dark ? "#1A1C23" : "#FFFFFF");
            Color text = Color.FromArgb(dark ? "#EAECEF" : "#111111");
            Color accent = Color.FromArgb(dark ? "#E8D4A2" : "#8A6D14");
            Color muted = Color.FromArgb(dark ? "#A9ADB8" : "#2D2D2D");
            SetValue(Shell.BackgroundColorProperty, surface);
            SetValue(Shell.TitleColorProperty, text);
            SetValue(Shell.ForegroundColorProperty, accent);
            SetValue(Shell.TabBarBackgroundColorProperty, surface);
            SetValue(Shell.TabBarForegroundColorProperty, accent);
            SetValue(Shell.TabBarTitleColorProperty, accent);
            SetValue(Shell.TabBarUnselectedColorProperty, muted);
            // Tab icons are baked PNGs (Android does not tint them like
            // text): pale gold is invisible on white, so Light uses the
            // dark-gold variant, Dark the pale-gold variant.
            foreach (var (tab, icon) in tabs)
                tab.Icon = dark ? icon + ".png" : icon + "_dark.png";
        }

        public static async Task RefreshUnreadAsync()
        {
            if (current == null || ApiClient.CurrentUser == null) return;
            var (ok, _, data) = await ApiClient.Get<MessageDto>("api/my/notifications/unread-count");
            if (!ok || data == null) return;
            string title = LanguageService.T("Alerts") +
                (data.Unread > 0 ? " (" + data.Unread + ")" : "");
            MainThread.BeginInvokeOnMainThread(() => current.alertsTab.Title = title);
        }
    }
}
