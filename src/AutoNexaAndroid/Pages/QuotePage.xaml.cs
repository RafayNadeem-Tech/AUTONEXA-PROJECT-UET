using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;
namespace AutoNexaAndroid.Pages
{
    // Quote form fixed to the tapped deal (no wrong-deal scroll mistake).
    public partial class QuotePage : ContentPage
    {
        private readonly DealDto deal;
        private readonly QuoteDto existing;
        private readonly BusyGuard guard = new BusyGuard();
        public QuotePage(DealDto deal, QuoteDto existing = null)
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            this.deal = deal; this.existing = existing;
            DealLabel.Text = deal.CarName;
            DealInfoLabel.Text = "Market PKR " + deal.BasePrice.ToString("N0") +
                "  |  " + deal.ProgressText + "  |  " + deal.DeadlineText;
            if (existing != null)
            {
                PriceEntry.Text = existing.QuotedPrice.ToString("0");
                DaysEntry.Text = existing.DeliveryDays.ToString();
                NotesEditor.Text = existing.Notes;
                SubmitButton.Text = "Update Quote";
                WithdrawButton.IsVisible = existing.Status == "Pending";
            }
        }
        private async void OnSubmitClicked(object sender, EventArgs e)
        {
            if (!decimal.TryParse((PriceEntry.Text ?? "").Trim(), out decimal price) ||
                price <= 0 || price >= deal.BasePrice)
            {
                Ui.SetStatus(StatusLabel, "Quoted price must be below market price PKR " +
                    deal.BasePrice.ToString("N0") + ".", StatusKind.Warning);
                return;
            }
            if (!int.TryParse((DaysEntry.Text ?? "").Trim(), out int days) || days < 1 || days > 365)
            { Ui.SetStatus(StatusLabel, "Delivery days must be 1 to 365.", StatusKind.Warning); return; }
            if (!guard.TryEnter()) return;
            try
            {
                var body = new
                {
                    dealId = deal.DealId, quotedPrice = price,
                    deliveryDays = days, notes = (NotesEditor.Text ?? "").Trim()
                };
                var (ok, message, _) = existing == null
                    ? await ApiClient.Post<MessageDto>("api/dealer/quotes", body)
                    : await ApiClient.Put<MessageDto>("api/dealer/quotes/" + existing.QuoteId, body);
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok) { await Ui.Alert(this, "Quote saved", message); await Navigation.PopAsync(); }
            }
            finally { guard.Exit(); }
        }
        private async void OnWithdrawClicked(object sender, EventArgs e)
        {
            if (existing == null) return;
            bool yes = await Ui.Confirm(this, "Withdraw quote?",
                "Admin will no longer see this quote as pending.", "Withdraw", "Cancel");
            if (!yes) return;
            var (ok, message, _) = await ApiClient.Post<MessageDto>(
                "api/dealer/quotes/" + existing.QuoteId + "/withdraw", new { });
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            if (ok) await Navigation.PopAsync();
        }
    }
}
