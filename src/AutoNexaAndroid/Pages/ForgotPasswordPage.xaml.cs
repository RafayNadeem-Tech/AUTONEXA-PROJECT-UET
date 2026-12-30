using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    public partial class ForgotPasswordPage : ContentPage
    {
        private readonly BusyGuard guard = new BusyGuard();
        private string attemptId;
        private int resendCooldownSeconds;
        private IDispatcherTimer cooldownTimer;
        public ForgotPasswordPage(string email = "")
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            EmailEntry.Text = email; UpdateStrength();
        }
        private void OnPasswordTextChanged(object sender, TextChangedEventArgs e) => UpdateStrength();
        private void UpdateStrength() => StrengthBar.Progress =
            PasswordUi.Update(PasswordEntry.Text, EmailEntry.Text, "", ChecklistLabel);
        private async void OnSendClicked(object sender, EventArgs e)
        {
            if (!guard.TryEnter()) return;
            try
            {
                LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
                var (ok, message, data) = await ApiClient.Post<MessageDto>(
                    "api/auth/forgot-password", new { email = (EmailEntry.Text ?? "").Trim() });
                if (ok || !string.IsNullOrWhiteSpace(data?.AttemptId))
                {
                    attemptId = data?.AttemptId;
                    OtpEntry.Text = "";
                    StartResendCooldown();
                }
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            }
            finally { LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false; guard.Exit(); }
        }
        // Resend inside the same attempt: server enforces 60-second
        // cooldown + caps and now answers honestly. Button counts
        // down so the wait is visible.
        private void StartResendCooldown()
        {
            resendCooldownSeconds = 60;
            ResendButton.IsEnabled = false;
            ResendButton.Text = "Resend OTP (" + resendCooldownSeconds + "s)";
            cooldownTimer?.Stop();
            cooldownTimer = Dispatcher.CreateTimer();
            cooldownTimer.Interval = TimeSpan.FromSeconds(1);
            cooldownTimer.Tick += (_, _) =>
            {
                resendCooldownSeconds--;
                if (resendCooldownSeconds <= 0)
                {
                    cooldownTimer.Stop();
                    ResendButton.IsEnabled = true;
                    ResendButton.Text = "Resend OTP";
                }
                else ResendButton.Text = "Resend OTP (" + resendCooldownSeconds + "s)";
            };
            cooldownTimer.Start();
        }
        private async void OnResendClicked(object sender, EventArgs e)
        {
            if (!guard.TryEnter()) return;
            try
            {
                ResendButton.IsEnabled = false;
                LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
                Ui.SetStatus(StatusLabel, "Sending new OTP email...");
                var (ok, message, data) = await ApiClient.Post<MessageDto>(
                    "api/auth/resend-otp", new
                    {
                        email = (EmailEntry.Text ?? "").Trim(),
                        purpose = "PasswordReset",
                        attemptId
                    });
                if (!string.IsNullOrWhiteSpace(data?.AttemptId))
                    attemptId = data.AttemptId;
                if (ok) { OtpEntry.Text = ""; StartResendCooldown(); }
                else ResendButton.IsEnabled = true;
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            }
            finally { LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false; guard.Exit(); }
        }
        private async void OnResetClicked(object sender, EventArgs e)
        {
            string email = (EmailEntry.Text ?? "").Trim();
            if (OtpEntry.Text?.Length != 6 || !OtpEntry.Text.All(char.IsAsciiDigit))
            { Ui.SetStatus(StatusLabel, "Enter all six digits.", StatusKind.Warning); return; }
            string weak = PasswordPolicy.Describe(PasswordEntry.Text, email, "");
            if (weak != "") { Ui.SetStatus(StatusLabel, weak, StatusKind.Warning); return; }
            if (PasswordEntry.Text != ConfirmEntry.Text)
            { Ui.SetStatus(StatusLabel, "Passwords do not match.", StatusKind.Warning); return; }
            if (!guard.TryEnter()) return;
            try
            {
                LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
                var (ok, message, _) = await ApiClient.Post<MessageDto>("api/auth/reset-password",
                    new { email, otp = (OtpEntry.Text ?? "").Trim(),
                          newPassword = PasswordEntry.Text ?? "", attemptId });
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok) { await Ui.Alert(this, "Password reset", message, "Login Now"); App.GoToLogin(); }
            }
            finally { LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false; guard.Exit(); }
        }
        private void OnTogglePasswordEntryClicked(object sender, EventArgs e)
            => PasswordUi.Toggle(PasswordEntry, sender as Button);
        private void OnToggleConfirmEntryClicked(object sender, EventArgs e)
            => PasswordUi.Toggle(ConfirmEntry, sender as Button);
    }
}
