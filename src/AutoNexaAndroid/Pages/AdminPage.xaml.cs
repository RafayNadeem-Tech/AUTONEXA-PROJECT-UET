using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Admin hub: load stats only. Each section loads when opened.
    public partial class AdminPage : ContentPage
    {
        private readonly BusyGuard guard = new BusyGuard();
        public AdminPage() { InitializeComponent(); Ui.ApplyLanguage(this); }
        protected override async void OnAppearing() { base.OnAppearing(); await Load(); }
        private async Task Load()
        {
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
            var (ok, message, stats) = await ApiClient.Get<StatsDto>("api/admin/stats");
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false;
            PullRefresh.IsRefreshing = false;
            if (!ok || stats == null) { Ui.SetStatus(StatusLabel, message, StatusKind.Error); return; }
            Ui.SetStatus(StatusLabel, "");
            UsersStatLabel.Text = stats.TotalUsers.ToString("N0");
            DealsStatLabel.Text = stats.LiveDeals.ToString("N0");
            BookingsStatLabel.Text = stats.TotalBookings.ToString("N0");
            PendingStatLabel.Text = stats.PendingProofs.ToString("N0");
            StatsLabel.Text = "Users: " + stats.TotalUsers + "  |  Live deals: " + stats.LiveDeals +
                "\nBookings: " + stats.TotalBookings +
                "\nTokens held (verified): PKR " + stats.TokensHeld.ToString("N0") +
                "\nTokens pending proof: PKR " + stats.TokensPending.ToString("N0") +
                "\nCommission estimate: PKR " + stats.CommissionEstimate.ToString("N0");
            QueueLabel.Text = "Waiting: " + stats.PendingProofs + " proof(s), " +
                stats.PendingRefunds + " refund(s), " + stats.OpenTickets + " ticket(s).";
            SmtpLabel.Text = stats.SmtpConfigured
                ? "Email OTP: SMTP configured on server."
                : "Email OTP: NOT configured. Set SMTP variables on server (README).";
        }
        private async void OnPullRefresh(object sender, EventArgs e) => await Load();
        private async void OnTestEmailClicked(object sender, EventArgs e)
        {
            if (!guard.TryEnter()) return;
            try
            {
                var (ok, message, _) = await ApiClient.Post<MessageDto>("api/admin/test-email", new { });
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            }
            finally { guard.Exit(); }
        }
        private async void OnMoneyClicked(object sender, EventArgs e) => await Navigation.PushAsync(new AdminMoneyPage());
        private async void OnCarsDealsClicked(object sender, EventArgs e) => await Navigation.PushAsync(new AdminCarsDealsPage());
        private async void OnUsersClicked(object sender, EventArgs e) => await Navigation.PushAsync(new AdminUsersPage());
        private async void OnSupportClicked(object sender, EventArgs e) => await Navigation.PushAsync(new AdminSupportPage());
        private async void OnMoreClicked(object sender, EventArgs e) => await Navigation.PushAsync(new AdminMorePage());
    }
}
