using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Login only. No Create Admin screen exists in v4 (terminal-only).
    public partial class LoginPage : ContentPage
    {
        private bool checkedOnce;
        private readonly BusyGuard guard = new BusyGuard();
        public LoginPage()
        {
            InitializeComponent();
            Ui.ApplyLanguage(this);
            WelcomeLabel.Text = LanguageService.T("Welcome");
            ThemePicker.SelectedItem = ThemeService.Current;
#if DEBUG
            ServerEntry.Text = ApiSettings.ServerHost;
            ServerLabel.Text = "Current server: " + ApiSettings.BaseUrl;
#else
            // Release: fixed HTTPS domain only, no server setting.
            ServerBox.IsVisible = false;
#endif
        }
        private async void OnSaveServerClicked(object sender, EventArgs e)
        {
            string error = ApiSettings.SaveServerHost(ServerEntry.Text ?? "");
            if (error != null)
            { Ui.SetStatus(StatusLabel, error, StatusKind.Warning); return; }
            ServerEntry.Text = ApiSettings.ServerHost;
            ServerLabel.Text = "Current server: " + ApiSettings.BaseUrl + " - testing...";
            var (ok, message) = await ApiClient.TestHealth();
            ServerLabel.Text = "Current server: " + ApiSettings.BaseUrl;
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
        }
        private void OnResetServerClicked(object sender, EventArgs e)
        {
            ApiSettings.ResetServerHost();
            ServerEntry.Text = ApiSettings.ServerHost;
            ServerLabel.Text = "Current server: " + ApiSettings.BaseUrl +
                " (USB cable + adb reverse)";
            Ui.SetStatus(StatusLabel,
                "Server reset to localhost for USB. Run adb reverse, then login.",
                StatusKind.Success);
        }
        protected override async void OnAppearing()
        {
            base.OnAppearing();
            if (Parent is NavigationPage nav)
            {
                var (bar, text) = ThemeService.NavBarColors();
                nav.BarBackgroundColor = bar; nav.BarTextColor = text;
            }
            if (checkedOnce) return;
            checkedOnce = true;
            if (await SessionStore.Restore()) App.GoToShell();
        }
        private async void OnLoginClicked(object sender, EventArgs e)
        {
            if (!guard.TryEnter()) return;
            try
            {
                string email = (EmailEntry.Text ?? "").Trim();
                if (email == "" || string.IsNullOrEmpty(PasswordEntry.Text))
                { Ui.SetStatus(StatusLabel, "Enter email and password.", StatusKind.Warning); return; }
                LoginButton.IsEnabled = false;
                LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
                Ui.SetStatus(StatusLabel, "Checking password and sending OTP email...");
                var (ok, message, data) = await ApiClient.Post<MessageDto>("api/auth/login",
                    new { email, password = PasswordEntry.Text ?? "" });
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok || !string.IsNullOrWhiteSpace(data?.AttemptId))
                    await Navigation.PushAsync(
                        new OtpVerifyPage(email, "Login", data?.AttemptId));
            }
            finally
            {
                LoginButton.IsEnabled = true;
                LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false;
                guard.Exit();
            }
        }
        private async void OnSignUpClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new SignUpPage());
        private async void OnForgotClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new ForgotPasswordPage((EmailEntry.Text ?? "").Trim()));
        private void OnThemeChanged(object sender, EventArgs e)
        {
            if (ThemePicker.SelectedItem is string choice)
            {
                ThemeService.Apply(choice, recreateRoot: true);
                if (Parent is NavigationPage nav)
                {
                    var (bar, text) = ThemeService.NavBarColors();
                    nav.BarBackgroundColor = bar; nav.BarTextColor = text;
                }
            }
        }
        private void OnTogglePasswordEntryClicked(object sender, EventArgs e)
            => PasswordUi.Toggle(PasswordEntry, sender as Button);
    }
}
