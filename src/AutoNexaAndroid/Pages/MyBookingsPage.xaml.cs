using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;

namespace AutoNexaAndroid.Pages
{
    // Bookings: one primary next step + More. Proof upload is multipart.
    public partial class MyBookingsPage : ContentPage
    {
        private readonly ObservableCollection<BookingDto> bookings = new ObservableCollection<BookingDto>();
        private readonly BusyGuard guard = new BusyGuard();
        private int page = 1;
        private bool hasMore = true;

        public MyBookingsPage()
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            Title = LanguageService.T("Bookings");
            HeaderTitle.Text = LanguageService.T("MyBookings");
            BookingsList.ItemsSource = bookings;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await LoadAsync(reset: true);
        }

        private async Task LoadAsync(bool reset)
        {
            if (!guard.TryEnter()) return;
            try
            {
                if (reset) { page = 1; hasMore = true; }
                if (bookings.Count == 0) SkeletonLayout.IsVisible = true;
                RetryButton.IsVisible = false;
                var bookingsTask = ApiClient.Get<List<BookingDto>>(
                    "api/my/bookings?page=" + page + "&pageSize=20");
                var refundsTask = ApiClient.Get<List<RefundDto>>("api/my/refunds");
                await Task.WhenAll(bookingsTask, refundsTask);
                var (ok, message, data) = bookingsTask.Result;
                if (!ok)
                {
                    Ui.SetStatus(StatusLabel, message, StatusKind.Error);
                    RetryButton.IsVisible = true;
                    return;
                }
                data ??= new List<BookingDto>();
                if (reset) bookings.Clear();
                foreach (var booking in data) bookings.Add(booking);
                hasMore = data.Count >= 20;
                var (_, _, refunds) = refundsTask.Result;
                RefundsLabel.Text = refunds == null || refunds.Count == 0 ? ""
                    : "Refunds: " + string.Join("  |  ",
                        refunds.Select(r => "#" + r.RefundId + " " + r.Status +
                            " PKR " + r.TokenAmount.ToString("N0")));
                Ui.SetStatus(StatusLabel, "");
            }
            finally
            {
                SkeletonLayout.IsVisible = false;
                PullRefresh.IsRefreshing = false;
                guard.Exit();
            }
        }

        private BookingDto FromButton(object sender)
            => (sender as Button)?.BindingContext as BookingDto;

        private readonly BusyGuard uploadGuard = new();
        private async void OnUploadProofClicked(object sender, EventArgs e)
        {
            var booking = FromButton(sender);
            if (booking == null) return;
            if (!booking.CanUpload || !uploadGuard.TryEnter()) return;
            try
            {
                string purpose = booking.Status == "PayOrderPending" ? "PayOrder" : "Token";
                var file = await FilePicker.Default.PickAsync(new PickOptions
                {
                    PickerTitle = "Select " + purpose + " proof (JPG, PNG, WebP or PDF, max 5 MB)",
                    FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                    {
                        { DevicePlatform.Android, new[] { "image/jpeg", "image/png", "image/webp", "application/pdf" } }
                    })
                });
                if (file == null) return;
                Ui.SetStatus(StatusLabel, "Uploading " + purpose + " proof...");
                using var stream = await file.OpenReadAsync();
                string contentType = file.ContentType ?? "application/octet-stream";
                var (ok, message, _) = await ApiClient.Upload(
                    "api/my/payment-proof/upload",
                    new Dictionary<string, string>
                    {
                        ["bookingId"] = booking.BookingId.ToString(),
                        ["purpose"] = purpose
                    },
                    new List<(string, string, string, Stream)>
                    {
                        ("file", file.FileName, contentType, stream)
                    });
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok) await LoadAsync(reset: true);
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                Ui.SetStatus(StatusLabel, "Could not open or upload the file. Choose a readable file and try again.", StatusKind.Error);
            }
            finally { uploadGuard.Exit(); }
        }

        private async void OnMoreClicked(object sender, EventArgs e)
        {
            var booking = FromButton(sender);
            if (booking == null) return;
            string choice = await DisplayActionSheetAsync(
                booking.CarName, "Cancel", null,
                "Receipt", "Pay Order", "Agreement", "Open Deal");
            switch (choice)
            {
                case "Receipt":
                    await Navigation.PushAsync(new ReceiptPage(booking.BookingId));
                    break;
                case "Pay Order":
                    await Navigation.PushAsync(new PayOrderPage(booking));
                    break;
                case "Agreement":
                    var (ok, message, agreement) = await ApiClient.Get<AgreementDto>(
                        "api/my/bookings/" + booking.BookingId + "/agreement");
                    if (!ok) Ui.SetStatus(StatusLabel, message, StatusKind.Error);
                    else await Share.Default.RequestAsync(new ShareTextRequest
                    {
                        Title = "AutoNexa Agreement " + agreement.AgreementId,
                        Text = agreement.AgreementText
                    });
                    break;
                case "Open Deal":
                    await Navigation.PushAsync(new DealDetailPage(booking.DealId));
                    break;
            }
        }

        private async void OnCancelClicked(object sender, EventArgs e)
        {
            var booking = FromButton(sender);
            if (booking != null) await Navigation.PushAsync(new CancelBookingPage(booking));
        }

        private async void OnSeeDealsClicked(object sender, EventArgs e)
        {
            if (Shell.Current != null) await Shell.Current.GoToAsync("//DealsPage");
        }
        private async void OnPullRefresh(object sender, EventArgs e) => await LoadAsync(reset: true);
        private async void OnRetryClicked(object sender, EventArgs e) => await LoadAsync(reset: true);
        private async void OnLoadMore(object sender, EventArgs e)
        {
            if (!hasMore || guard.IsBusy) return;
            page++; await LoadAsync(reset: false);
        }
    }
}
