using System;
using System.Linq;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // OTP screen for both purposes: "SignUp" (verify account) and
    // "Login" (finish login, receive session token). OTP itself is
    // only in the email - the app never receives or shows it.
    public partial class OtpVerifyPage : ContentPage
    {
        private readonly string email;
        private readonly string purpose;
        private string attemptId;

        public OtpVerifyPage(string email, string purpose, string attemptId = null)
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            this.email = email;
            this.purpose = purpose;
            this.attemptId = attemptId;
            InfoLabel.Text = "We sent a 6-digit OTP to " + email +
                ". Check inbox and spam folder.";
        }

        private Entry[] OtpBoxes => new[]
            { OtpBox1, OtpBox2, OtpBox3, OtpBox4, OtpBox5, OtpBox6 };

        private string OtpCode() =>
            string.Concat(OtpBoxes.Select(b => (b.Text ?? "").Trim()));

        // One digit per box, auto-advance; a pasted full code fills all boxes.
        private void OnOtpBoxChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is not Entry box) return;
            string text = (box.Text ?? "").Trim();
            var boxes = OtpBoxes;
            int index = Array.IndexOf(boxes, box);
            if (text.Length > 1)
            {
                string digits = new string(text.Where(char.IsDigit).ToArray());
                for (int i = 0; i < boxes.Length; i++)
                    boxes[i].Text = i < digits.Length ? digits[i].ToString() : "";
                boxes[Math.Min(digits.Length, boxes.Length - 1)].Focus();
                return;
            }
            if (text.Length == 1 && index >= 0 && index < boxes.Length - 1)
                boxes[index + 1].Focus();
        }

        private async void OnVerifyClicked(object sender, EventArgs e)
        {
            string otp = OtpCode();
            if (otp.Length != 6 || !otp.All(char.IsAsciiDigit))
            {
                Ui.SetStatus(StatusLabel, "Enter all six digits.", StatusKind.Error);
                return;
            }
            ResendButton.IsEnabled = VerifyButton.IsEnabled = false; LoadingIndicator.IsRunning = true; LoadingIndicator.IsVisible = true;
            if (purpose == "Login")
            {
                var (ok, message, data) = await ApiClient.Post<MessageDto>(
                    "api/auth/login-otp", new { email, otp, attemptId });
                ResendButton.IsEnabled = VerifyButton.IsEnabled = true; LoadingIndicator.IsRunning = false; LoadingIndicator.IsVisible = false;
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok && data != null && data.Token != null)
                {
                    await SessionStore.Save(data.Token, data.User);
                    App.GoToShell();
                }
            }
            else
            {
                var (ok, message, _) = await ApiClient.Post<MessageDto>(
                    "api/auth/verify-otp", new { email, otp, attemptId });
                ResendButton.IsEnabled = VerifyButton.IsEnabled = true; LoadingIndicator.IsRunning = false; LoadingIndicator.IsVisible = false;
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok)
                {
                    await Ui.Alert(this, "Verified", message, "Login Now");
                    App.GoToLogin();
                }
            }
        }

        private async void OnResendClicked(object sender, EventArgs e)
        {
            ResendButton.IsEnabled = VerifyButton.IsEnabled = false;
            Ui.SetStatus(StatusLabel, "Sending new OTP email...");
            var (ok, message, data) = await ApiClient.Post<MessageDto>(
                "api/auth/resend-otp", new { email, purpose, attemptId });
            ResendButton.IsEnabled = VerifyButton.IsEnabled = true;
            if (ok && data != null && !string.IsNullOrWhiteSpace(data.AttemptId))
                attemptId = data.AttemptId;
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
        }
    }
}
