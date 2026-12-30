using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Admin user detail: every field clearly visible, full CNIC for
    // verification, same actions as the users list.
    public partial class AdminUserDetailPage : ContentPage
    {
        private readonly UserDto user;
        private readonly BusyGuard guard = new BusyGuard();
        public AdminUserDetailPage(UserDto user)
        {
            InitializeComponent();
            this.user = user;
            NameLabel.Text = user.FullName;
            RoleLabel.Text = user.RoleText;
            IdLabel.Text = user.UserId.ToString();
            FullNameLabel.Text = user.FullName;
            EmailLabel.Text = user.Email;
            PhoneLabel.Text = string.IsNullOrWhiteSpace(user.PhoneNumber) ? "Not given" : user.PhoneNumber;
            RoleValueLabel.Text = user.Role;
            CnicLabel.Text = string.IsNullOrWhiteSpace(user.CnicMasked) ? "CNIC not submitted" : user.CnicMasked;
            IdentityLabel.Text = user.FriendlyIdentity + " (" + user.IdentityStatus + ")";
            StatusLabel.Text = user.StatusText;
            VerifyButton.IsVisible = user.CanVerifyIdentity;
            RejectButton.IsVisible = user.CanRejectIdentity;
            bool isAdmin = user.Role == "Admin";
            ToggleButton.IsVisible = !isAdmin;
            RoleButton.IsVisible = !isAdmin;
        }
        private async Task Act(string path, object body, string title, string text)
        {
            if (!await Ui.Confirm(this, title, text, "Yes", "Cancel")) return;
            if (!guard.TryEnter()) return;
            try {
                var (ok, message, _) = await ApiClient.Post<MessageDto>(path, body ?? new { });
                Ui.SetStatus(MessageLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok) await Navigation.PopAsync();
            } finally { guard.Exit(); }
        }
        private async void OnVerifyClicked(object sender, EventArgs e)
            => await Act("api/admin/users/" + user.UserId + "/identity", new { note = "Verified" },
                "Verify identity?", "Only verify after you checked the full CNIC above. Manual review, not NADRA.");
        private async void OnRejectClicked(object sender, EventArgs e)
            => await Act("api/admin/users/" + user.UserId + "/identity", new { note = "Rejected" },
                "Reject identity?", user.FullName + " will be told to submit again or contact support.");
        private async void OnToggleClicked(object sender, EventArgs e)
            => await Act("api/admin/users/" + user.UserId + (user.IsActive ? "/deactivate" : "/activate"),
                new { }, user.IsActive ? "Deactivate user?" : "Activate user?", user.FullName);
        private async void OnRoleClicked(object sender, EventArgs e)
        {
            string role = await DisplayActionSheetAsync("Role for " + user.FullName, "Cancel", null, "Buyer", "Dealer");
            if (role == "Buyer" || role == "Dealer")
                await Act("api/admin/users/" + user.UserId + "/role", new { role },
                    "Change role?", user.FullName + " will become " + role + " and must login again.");
        }
    }
}
