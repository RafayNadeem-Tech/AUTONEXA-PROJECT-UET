using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // One form page (not 4 popups) with review before submit.
    public partial class PayOrderPage : ContentPage
    {
        private readonly BookingDto booking;
        private readonly BusyGuard guard = new BusyGuard();
        public PayOrderPage(BookingDto booking)
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            this.booking = booking;
            InfoLabel.Text = booking.CarName + "  |  Booking #" + booking.BookingId;
        }
        private async void OnSubmitClicked(object sender, EventArgs e)
        {
            if (!decimal.TryParse((AmountEntry.Text ?? "").Trim(), out decimal amount) ||
                amount <= 0 || amount != Math.Floor(amount))
            { Ui.SetStatus(StatusLabel, "Amount must be whole rupees greater than zero.", StatusKind.Warning); return; }
            if (string.IsNullOrWhiteSpace(NumberEntry.Text) ||
                string.IsNullOrWhiteSpace(BankEntry.Text) ||
                string.IsNullOrWhiteSpace(PayableEntry.Text))
            { Ui.SetStatus(StatusLabel, "Enter pay order number, bank and payable-to.", StatusKind.Warning); return; }
            bool yes = await Ui.Confirm(this, "Check pay order",
                "Amount PKR " + amount.ToString("N0") + "\nPay order " + NumberEntry.Text.Trim() +
                "\nBank " + BankEntry.Text.Trim() + "\nPayable to " + PayableEntry.Text.Trim() +
                "\n\nRecord it as PendingVerification?",
                "Record", "Back");
            if (!yes || !guard.TryEnter()) return;
            try
            {
                LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
                var (ok, message, _) = await ApiClient.Post<MessageDto>(
                    "api/my/bookings/" + booking.BookingId + "/payorder", new
                    {
                        amount,
                        payOrderNumber = NumberEntry.Text.Trim(),
                        bankName = BankEntry.Text.Trim(),
                        branch = (BranchEntry.Text ?? "").Trim(),
                        payableTo = PayableEntry.Text.Trim()
                    });
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok)
                {
                    await Ui.Alert(this, "Pay order recorded",
                        message + "\n\nAdmin will confirm with you directly. No upload needed.");
                    await Navigation.PopAsync();
                }
            }
            finally { LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false; guard.Exit(); }
        }
    }
}
