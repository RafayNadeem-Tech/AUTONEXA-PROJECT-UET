using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;
namespace AutoNexaAndroid.Pages
{
    public partial class SecurityPage : ContentPage
    {
        private string deleteAttemptId;
        private readonly BusyGuard guard = new BusyGuard();
        public SecurityPage()
        {
            InitializeComponent(); Ui.ApplyLanguage(this); UpdateStrength();
        }
        private void OnNewPasswordTextChanged(object sender, TextChangedEventArgs e) => UpdateStrength();
        private void UpdateStrength()
        {
            var user = ApiClient.CurrentUser;
            StrengthBar.Progress = PasswordUi.Update(NewPasswordEntry.Text,
                user?.Email ?? "", user?.FullName ?? "", ChecklistLabel);
        }
        private async void OnChangePasswordClicked(object sender, EventArgs e)
        {
            var user = ApiClient.CurrentUser;
            string weak = PasswordPolicy.Describe(NewPasswordEntry.Text,
                user?.Email ?? "", user?.FullName ?? "");
            if (weak != "") { Ui.SetStatus(StatusLabel, weak, StatusKind.Warning); return; }
            if (!guard.TryEnter()) return;
            try
            {
                var (ok, message, _) = await ApiClient.Post<MessageDto>("api/auth/change-password",
                    new { oldPassword = OldPasswordEntry.Text ?? "", newPassword = NewPasswordEntry.Text ?? "" });
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok)
                {
                    await Ui.Alert(this, "Password changed", message, "Login Again");
                    await SessionStore.Clear();
                    App.GoToLogin();
                }
            }
            finally { guard.Exit(); }
        }
        private async void OnRequestDeleteOtpClicked(object sender, EventArgs e)
        {
            var (ok, message, data) = await ApiClient.Post<MessageDto>(
                "api/auth/delete-account/request-otp",
                new { password = DeletePasswordEntry.Text ?? "" });
            if (ok || !string.IsNullOrWhiteSpace(data?.AttemptId)) deleteAttemptId = data?.AttemptId;
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
        }
        private async void OnDeleteAccountClicked(object sender, EventArgs e)
        {
            if ((DeleteTypeEntry.Text ?? "").Trim() != "DELETE")
            { Ui.SetStatus(StatusLabel, "Type DELETE to confirm.", StatusKind.Warning); return; }
            bool yes = await Ui.Confirm(this, "Delete account permanently?",
                "Your account and personal data will be deleted. This cannot be undone.",
                "Delete Permanently", "Cancel");
            if (!yes) return;
            var (ok, message, _) = await ApiClient.Post<MessageDto>("api/auth/delete-account",
                new
                {
                    password = DeletePasswordEntry.Text ?? "",
                    otp = (DeleteOtpEntry.Text ?? "").Trim(),
                    confirm = (DeleteTypeEntry.Text ?? "").Trim(),
                    attemptId = deleteAttemptId
                });
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            if (ok) { await SessionStore.Clear(); App.GoToLogin(); }
        }
        private void OnToggleOldPasswordEntryClicked(object sender, EventArgs e)
            => PasswordUi.Toggle(OldPasswordEntry, sender as Button);
        private void OnToggleNewPasswordEntryClicked(object sender, EventArgs e)
            => PasswordUi.Toggle(NewPasswordEntry, sender as Button);
        private void OnToggleDeletePasswordEntryClicked(object sender, EventArgs e)
            => PasswordUi.Toggle(DeletePasswordEntry, sender as Button);
    }
}
