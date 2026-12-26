using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;
namespace AutoNexaAndroid.Pages
{
    public partial class AppearancePage : ContentPage
    {
        private bool ready;
        public AppearancePage()
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            LanguagePicker.SelectedItem = LanguageService.Current;
            MotionSwitch.IsToggled = Motion.ReducedMotion;
            RefreshThemeButtons();
            ThemeService.RegisterWeak(this, RefreshThemeButtons);
            ready = true;
        }
        private void RefreshThemeButtons()
        {
            bool dark = ThemeService.Current == ThemeService.Dark;
            LightButton.Style = (Style)Application.Current.Resources[
                dark ? "SecondaryButton" : "ChipSelectedButton"];
            DarkButton.Style = (Style)Application.Current.Resources[
                dark ? "ChipSelectedButton" : "SecondaryButton"];
            LightButton.MinimumHeightRequest = 54;
            DarkButton.MinimumHeightRequest = 54;
        }
        private void ApplyTheme(string choice)
        {
            ThemeService.Apply(choice, recreateRoot: true);
            RefreshThemeButtons();
            Ui.SetStatus(StatusLabel, "Theme: " + choice, StatusKind.Success);
        }
        private void OnLightClicked(object sender, EventArgs e) => ApplyTheme(ThemeService.Light);
        private void OnDarkClicked(object sender, EventArgs e) => ApplyTheme(ThemeService.Dark);
        private void OnMotionToggled(object sender, ToggledEventArgs e)
        {
            if (!ready) return;
            Motion.ReducedMotion = e.Value;
            Ui.SetStatus(StatusLabel, e.Value
                ? "Reduced Motion on. Animations are off."
                : "Reduced Motion off. Animations are on.", StatusKind.Success);
        }
        private void OnLanguageChanged(object sender, EventArgs e)
        {
            if (!ready || LanguagePicker.SelectedItem is not string choice) return;
            LanguageService.Set(choice);
            // Instant switch: rebuild shell with new titles + RTL.
            App.GoToShell();
        }
    }
}
