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
            ready = true;
        }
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
