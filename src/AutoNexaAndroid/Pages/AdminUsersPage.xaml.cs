using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Admin users: search + paging, identity review, active toggle,
    // Buyer/Dealer role only. Admin is terminal-created, never in app.
    public partial class AdminUsersPage : ContentPage
    {
        private readonly ObservableCollection<UserDto> users = new ObservableCollection<UserDto>();
        private readonly BusyGuard guard = new BusyGuard();
        private int page = 1; private bool hasMore = true; private bool loading;
        // Segregated lists: Pending review / Verified people / All.
        private string identityFilter = "Pending";
        public AdminUsersPage() { InitializeComponent(); Ui.ApplyLanguage(this); UsersList.ItemsSource = users; }
        protected override async void OnAppearing() { base.OnAppearing(); if (users.Count == 0) await Load(true); }
        private async Task Load(bool reset)
        {
            if (loading) return; loading = true;
            if (reset) { page = 1; hasMore = true; users.Clear(); }
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
            string q = Uri.EscapeDataString(SearchBox.Text?.Trim() ?? "");
            var (ok, message, data) = await ApiClient.Get<List<UserDto>>(
                "api/admin/users?page=" + page + "&pageSize=50&search=" + q +
                "&identity=" + identityFilter);
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false;
            PullRefresh.IsRefreshing = false; loading = false;
            if (!ok) { Ui.SetStatus(StatusLabel, message, StatusKind.Error); return; }
            Ui.SetStatus(StatusLabel, "");
            if (data != null) foreach (var u in data) users.Add(u);
            hasMore = data != null && data.Count == 50; if (hasMore) page++;
            CountLabel.Text = users.Count + " user(s) loaded - " +
                (identityFilter == "Pending" ? "waiting for identity review"
                 : identityFilter == "Verified" ? "already verified people"
                 : "all users") + (hasMore ? " - scroll for more" : "");
        }
        private async Task ShowFilter(string filter)
        {
            identityFilter = filter;
            PendingChip.Style = (Style)Application.Current.Resources[filter == "Pending" ? "ChipSelectedButton" : "ChipButton"];
            VerifiedChip.Style = (Style)Application.Current.Resources[filter == "Verified" ? "ChipSelectedButton" : "ChipButton"];
            AllChip.Style = (Style)Application.Current.Resources[filter == "" ? "ChipSelectedButton" : "ChipButton"];
            await Load(true);
        }
        private async void OnExportClicked(object sender, EventArgs e)
        {
            if (!guard.TryEnter()) return;
            try {
                var (ok, message, bytes, _) = await ApiClient.Download("api/admin/users/export.csv");
                if (!ok || bytes == null) { Ui.SetStatus(StatusLabel, message, StatusKind.Error); return; }
                string path = System.IO.Path.Combine(FileSystem.CacheDirectory, "AutoNexa_Users.csv");
                await System.IO.File.WriteAllBytesAsync(path, bytes);
                Ui.SetStatus(StatusLabel, "Excel file ready. Choose where to save or share it.", StatusKind.Success);
                await Share.Default.RequestAsync(new ShareFileRequest
                { Title = "AutoNexa users Excel file", File = new ShareFile(path) });
            } finally { guard.Exit(); }
        }
        private async void OnPendingClicked(object sender, EventArgs e) => await ShowFilter("Pending");
        private async void OnVerifiedClicked(object sender, EventArgs e) => await ShowFilter("Verified");
        private async void OnAllClicked(object sender, EventArgs e) => await ShowFilter("");
        private async void OnSearch(object sender, EventArgs e) => await Load(true);
        private async void OnPullRefresh(object sender, EventArgs e) => await Load(true);
        private async void OnLoadMore(object sender, EventArgs e) { if (hasMore) await Load(false); }
        private UserDto Item(object sender) => ((BindableObject)sender).BindingContext as UserDto;
        private async void OnUserTapped(object sender, EventArgs e)
        { var u = Item(sender); if (u != null) await Navigation.PushAsync(new AdminUserDetailPage(u)); }
        private async Task Act(string path, object body, string confirmTitle = null, string confirmText = null)
        {
            if (confirmTitle != null && !await Ui.Confirm(this, confirmTitle, confirmText, "Yes", "Cancel")) return;
            if (!guard.TryEnter()) return;
            try {
                var (ok, message, _) = await ApiClient.Post<MessageDto>(path, body ?? new { });
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok) await Load(true);
            } finally { guard.Exit(); }
        }
        private async void OnVerifyIdentityClicked(object sender, EventArgs e)
        { var u = Item(sender); if (u != null) await Act("api/admin/users/" + u.UserId + "/identity", new { note = "Verified" }, "Verify identity?", "Only verify after you checked the submitted CNIC. This is manual review, not NADRA."); }
        private async void OnRejectIdentityClicked(object sender, EventArgs e)
        { var u = Item(sender); if (u != null) await Act("api/admin/users/" + u.UserId + "/identity", new { note = "Rejected" }, "Reject identity?", u.FullName + " will be told to submit again or contact support."); }
        private async void OnToggleActiveClicked(object sender, EventArgs e)
        { var u = Item(sender); if (u == null) return; if (u.Role == "Admin") { Ui.SetStatus(StatusLabel, "Admin account cannot be deactivated in app.", StatusKind.Warning); return; }
          await Act("api/admin/users/" + u.UserId + (u.IsActive ? "/deactivate" : "/activate"), new { }, u.IsActive ? "Deactivate user?" : "Activate user?", u.FullName); }
        private async void OnRoleClicked(object sender, EventArgs e)
        { var u = Item(sender); if (u == null) return; if (u.Role == "Admin") { Ui.SetStatus(StatusLabel, "Admin role is terminal-only and cannot change in app.", StatusKind.Warning); return; }
          string role = await DisplayActionSheetAsync("Role for " + u.FullName, "Cancel", null, "Buyer", "Dealer");
          if (role == "Buyer" || role == "Dealer") await Act("api/admin/users/" + u.UserId + "/role", new { role }, "Change role?", u.FullName + " will become " + role + " and must login again."); }
    }
}
