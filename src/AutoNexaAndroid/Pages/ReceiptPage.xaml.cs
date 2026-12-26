using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    public partial class ReceiptPage : ContentPage
    {
        private readonly int bookingId;
        private ReceiptDto receipt;
        private readonly ObservableCollection<PaymentDto> payments =
            new ObservableCollection<PaymentDto>();
        public ReceiptPage(int bookingId)
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            this.bookingId = bookingId;
            PaymentsList.ItemsSource = payments;
        }
        protected override async void OnAppearing() { base.OnAppearing(); await Load(); }
        private async Task Load()
        {
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
            var (ok, message, data) = await ApiClient.Get<ReceiptDto>(
                "api/my/bookings/" + bookingId + "/receipt");
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false;
            PullRefresh.IsRefreshing = false;
            if (!ok || data == null)
            {
                Ui.SetStatus(StatusLabel, message, StatusKind.Warning);
                ShareButton.IsEnabled = false;
                return;
            }
            receipt = data;
            Ui.SetStatus(StatusLabel, "");
            ShareButton.IsEnabled = true;
            ReceiptNumberLabel.Text = "Receipt " + data.ReceiptNumber;
            CarLabel.Text = data.CarName;
            AmountLabel.Text = data.AmountText + " verified";
            IssuedToLabel.Text = "Issued to: " + data.IssuedTo + "  |  " + data.PaymentType;
            DateLabel.Text = data.DateText;
            BookingStatusLabel.Text = "Booking: " + data.BookingStatus +
                "  |  Token: " + data.TokenStatus;
            payments.Clear();
            foreach (var payment in data.Payments) payments.Add(payment);
            PaymentsList.HeightRequest = payments.Count * 92;
        }
        private async void OnShareClicked(object sender, EventArgs e)
        {
            if (receipt == null) return;
            await Share.Default.RequestAsync(new ShareTextRequest
            {
                Title = "AutoNexa Receipt " + receipt.ReceiptNumber,
                Text = receipt.ShareText
            });
        }
        private async void OnPullRefresh(object sender, EventArgs e) => await Load();
    }
}
