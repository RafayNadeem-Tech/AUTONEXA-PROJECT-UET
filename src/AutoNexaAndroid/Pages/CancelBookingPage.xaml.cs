using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Correct refund wording: pending = no money held; held = Requested
    // -> Approved -> Paid. Never "marked Refunded" instantly.
    public partial class CancelBookingPage : ContentPage
    {
        private readonly BookingDto booking;
        private readonly BusyGuard guard = new BusyGuard();
        public CancelBookingPage(BookingDto booking)
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            this.booking = booking;
            InfoLabel.Text = booking.CarName + "  |  " + booking.TokenText;
            bool held = booking.TokenStatus == "Held";
            BankLayout.IsVisible = held;
            RefundLabel.Text = held
                ? "Token money is Held. Cancelling creates a refund request: Requested, then Admin Approved, then Paid to your bank. It is not instant."
                : "Token is still pending verification. No verified money is held, so cancelling needs no refund.";
        }
        private async void OnCancelClicked(object sender, EventArgs e)
        {
            if (booking.TokenStatus == "Held" &&
                (string.IsNullOrWhiteSpace(BankEntry.Text) ||
                 string.IsNullOrWhiteSpace(TitleEntry.Text) ||
                 string.IsNullOrWhiteSpace(AccountEntry.Text)))
            {
                Ui.SetStatus(StatusLabel, "Enter bank name, account title and account number for refund.",
                    StatusKind.Warning);
                return;
            }
            if (!guard.TryEnter()) return;
            try
            {
                LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
                var (ok, message, _) = await ApiClient.Post<MessageDto>(
                    "api/my/bookings/" + booking.BookingId + "/cancel", new
                    {
                        bankName = (BankEntry.Text ?? "").Trim(),
                        accountTitle = (TitleEntry.Text ?? "").Trim(),
                        accountNumber = (AccountEntry.Text ?? "").Trim()
                    });
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok) { await Ui.Alert(this, "Booking cancelled", message); await Navigation.PopAsync(); }
            }
            finally { LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false; guard.Exit(); }
        }
        private async void OnKeepClicked(object sender, EventArgs e) => await Navigation.PopAsync();
    }
}
