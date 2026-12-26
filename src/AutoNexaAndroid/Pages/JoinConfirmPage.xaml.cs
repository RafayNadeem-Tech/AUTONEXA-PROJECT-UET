using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Confirmation sheet/page before Join: token, refund rule, deadline.
    public partial class JoinConfirmPage : ContentPage
    {
        private readonly DealDto deal;
        private readonly BusyGuard guard = new BusyGuard();
        public JoinConfirmPage(DealDto deal)
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            this.deal = deal;
            CarLabel.Text = deal.CarName;
            PriceLabel.Text = "Market PKR " + deal.BasePrice.ToString("N0") +
                "  |  Group PKR " + deal.GroupPrice.ToString("N0") +
                "  |  " + deal.SavingOnlyText;
            SeatsLabel.Text = deal.ProgressText;
            DeadlineLabel.Text = deal.DeadlineText;
            DeadlineLabel.TextColor = deal.DeadlineColor;
            ThemeService.RegisterWeak(this, () => DeadlineLabel.TextColor = deal.DeadlineColor);
        }
        private void OnTokenChipClicked(object sender, EventArgs e)
        {
            string text = (sender as Button)?.Text ?? "25,000";
            TokenEntry.Text = text.Replace(",", "");
            Chip25.Style = (Style)Application.Current.Resources[text == "25,000" ? "ChipSelectedButton" : "ChipButton"];
            Chip35.Style = (Style)Application.Current.Resources[text == "35,000" ? "ChipSelectedButton" : "ChipButton"];
            Chip50.Style = (Style)Application.Current.Resources[text == "50,000" ? "ChipSelectedButton" : "ChipButton"];
        }
        private async void OnConfirmClicked(object sender, EventArgs e)
        {
            if (!decimal.TryParse((TokenEntry.Text ?? "").Trim(), out decimal token) ||
                token < 25000 || token > 50000)
            {
                Ui.SetStatus(StatusLabel, "Token must be PKR 25,000 to 50,000.", StatusKind.Warning);
                return;
            }
            if (!guard.TryEnter()) return;
            try
            {
                ConfirmButton.IsEnabled = false;
                LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
                var (ok, message, data) = await ApiClient.Post<MessageDto>(
                    "api/deals/" + deal.DealId + "/join", new { tokenAmount = token });
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok)
                {
                    await Ui.Alert(this, "Seat reserved", message, "Go to Bookings");
                    if (Shell.Current != null) await Shell.Current.GoToAsync("//MyBookingsPage");
                    else await Navigation.PopAsync();
                }
            }
            finally
            {
                ConfirmButton.IsEnabled = true;
                LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false;
                guard.Exit();
            }
        }
        private async void OnCancelClicked(object sender, EventArgs e)
            => await Navigation.PopAsync();
    }
}
