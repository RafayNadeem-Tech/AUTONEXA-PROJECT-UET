using System;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Buyer sign up. Role is always Buyer; Admin promotes dealers.
    public partial class SignUpPage : ContentPage
    {
        private readonly BusyGuard guard = new BusyGuard();
        public SignUpPage() { InitializeComponent(); Ui.ApplyLanguage(this); CnicInput.Attach(CnicEntry); UpdateStrength(); }

        private void OnPasswordTextChanged(object sender, TextChangedEventArgs e) => UpdateStrength();

        private void UpdateStrength()
        {
            StrengthBar.Progress = PasswordUi.Update(
                PasswordEntry.Text, EmailEntry.Text, NameEntry.Text, ChecklistLabel);
        }

        private async void OnSignUpClicked(object sender, EventArgs e)
        {
            string email = (EmailEntry.Text ?? "").Trim();
            // App checks strength first; server checks again (real security).
            string weak = PasswordPolicy.Describe(PasswordEntry.Text, email, NameEntry.Text);
            if (weak != "") { Ui.SetStatus(StatusLabel, weak, StatusKind.Warning); return; }
            if (PasswordEntry.Text != ConfirmEntry.Text)
            { Ui.SetStatus(StatusLabel, "Passwords do not match.", StatusKind.Warning); return; }
            if (!string.IsNullOrWhiteSpace(CnicEntry.Text) && !CnicInput.IsValid(CnicEntry.Text))
            { Ui.SetStatus(StatusLabel, CnicInput.ExampleMessage, StatusKind.Warning); return; }

            if (!guard.TryEnter()) return;
            try {
            SubmitButton.IsEnabled = false; LoadingIndicator.IsRunning = true; LoadingIndicator.IsVisible = true;
            Ui.SetStatus(StatusLabel, "Creating account and sending OTP email...");
            var (ok, message, data) = await ApiClient.Post<MessageDto>("api/auth/signup", new
            {
                fullName = (NameEntry.Text ?? "").Trim(),
                email,
                phoneNumber = (PhoneEntry.Text ?? "").Trim(),
                password = PasswordEntry.Text ?? "",
                confirmPassword = ConfirmEntry.Text ?? "",
                cnic = CnicInput.Format(CnicEntry.Text),
                referralCode = ""
            });
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            if (ok || !string.IsNullOrWhiteSpace(data?.AttemptId))
                await Navigation.PushAsync(new OtpVerifyPage(email, "SignUp", data?.AttemptId));
            } finally {
                SubmitButton.IsEnabled = true;
                LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false;
                guard.Exit();
            }
        }
        private void OnTogglePasswordEntryClicked(object sender, EventArgs e)
            => PasswordUi.Toggle(PasswordEntry, sender as Button);
        private void OnToggleConfirmEntryClicked(object sender, EventArgs e)
            => PasswordUi.Toggle(ConfirmEntry, sender as Button);
    }
}
