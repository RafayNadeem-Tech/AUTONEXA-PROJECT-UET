using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Deal detail: group progress hero, price sheet, EMI sliders,
    // sticky Join bar (64-72dp), share group, honest trust words.
    public partial class DealDetailPage : ContentPage
    {
        private readonly int dealId;
        private DealDto deal;
        private readonly ObservableCollection<CarImageDto> images = new ObservableCollection<CarImageDto>();
        private readonly ObservableCollection<QuoteDto> quotes = new ObservableCollection<QuoteDto>();
        private bool loaded;

        public DealDetailPage(DealDto dto) : this(dto?.DealId ?? 0) { deal = dto; }
        public DealDetailPage(int dealId)
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            this.dealId = dealId;
            Gallery.ItemsSource = images;
            QuotesList.ItemsSource = quotes;
            if (deal != null) ShowDeal(deal);
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            if (!loaded) { loaded = true; await Load(); }
        }

        private async Task Load()
        {
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
            try
            {
                var (ok, message, fresh) = await ApiClient.Get<DealDto>("api/deals/" + dealId);
                if (!ok || fresh == null)
                {
                    Ui.SetStatus(StatusLabel, message, StatusKind.Error);
                    return;
                }
                deal = fresh; ShowDeal(deal);
                var imgTask = ApiClient.Get<List<CarImageDto>>(
                    "api/cars/" + deal.VehicleId + "/images");
                var quoteTask = ApiClient.CurrentUser?.Role is "Admin" or "Dealer"
                    ? ApiClient.Get<List<QuoteDto>>("api/quotes?dealId=" + dealId) : null;
                images.Clear();
                var (_, _, imgs) = await imgTask;
                if (imgs != null && imgs.Count > 0)
                    foreach (var img in imgs) images.Add(img);
                else images.Add(new CarImageDto { ImageUrl = deal.ImageUrl });
                GalleryCounter.Text = "1 / " + images.Count;
                quotes.Clear();
                if (quoteTask == null)
                {
                    QuotesInfoLabel.Text = "Dealer quotes are private.";
                    return;
                }
                var (qOk, _, qs) = await quoteTask;
                if (qOk && qs != null) foreach (var q in qs) quotes.Add(q);
                QuotesList.HeightRequest = quotes.Count * 130;
                QuotesInfoLabel.Text = qOk
                    ? (quotes.Count == 0 ? "No dealer quotes yet for this deal." : "")
                    : "Quotes are visible to Dealer and Admin. Buyers see the locked group price above.";
            }
            finally { LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false; }
        }

        private void ShowDeal(DealDto d)
        {
            Title = d.CarName;
            StatusBadge.Text = d.StatusText;
            ThemeService.RegisterWeak(this, () =>
            {
                if (deal == null) return;
                DeadlineLabel.TextColor = deal.DeadlineColor;
                SavingLabel.TextColor = deal.SavingColor;
                StickySavingLabel.TextColor = deal.SavingColor;
                GroupProgress.ProgressColor = deal.ProgressColor;
            });
            TitleLabel.Text = d.CarName;
            SpecLabel.Text = d.SpecText;
            GroupProgress.Progress = d.Progress;
            GroupProgress.ProgressColor = d.ProgressColor;
            ProgressLabel.Text = d.ProgressText;
            DeadlineLabel.Text = d.DeadlineText;
            DeadlineLabel.TextColor = d.DeadlineColor;
            DealerLabel.Text = "Dealer: " + d.DealerName +
                (d.PriceLocked ? "  |  Price locked in writing" : "  |  Quote pending");
            PriceLabel.Text = "Market PKR " + d.BasePrice.ToString("N0");
            GroupPriceLabel.Text = "PKR " + d.GroupPrice.ToString("N0");
            SavingLabel.Text = d.SavingOnlyText;
            SavingLabel.TextColor = d.SavingColor;
            PriceSheetLabel.Text = "Price sheet: Market PKR " + d.BasePrice.ToString("N0") +
                " - saving PKR " + d.Saving.ToString("N0") +
                " = group PKR " + d.GroupPrice.ToString("N0") +
                ". Registration, insurance and extras are separate unless dealer quote says included.";
            HeartButton.Text = d.HeartText;
            StickyPriceLabel.Text = "PKR " + d.GroupPrice.ToString("N0");
            StickySavingLabel.Text = d.SavingOnlyText + "  |  " + d.SeatsLeft + " left";
            StickySavingLabel.TextColor = d.SavingColor;
            bool isBuyer = ApiClient.CurrentUser?.Role == "Buyer";
            JoinButton.IsVisible = isBuyer && d.Status == "Open";
            JoinInfoLabel.Text = isBuyer
                ? (d.Status == "Open"
                    ? "Joining reserves your seat. Token stays pending until Admin verifies proof."
                    : "Joining is closed for this deal (" + d.Status + ").")
                : "Only Buyer accounts join deals. " +
                  (ApiClient.CurrentUser?.Role == "Dealer"
                      ? "As Dealer, submit your quote from Profile > Dealer."
                      : "As Admin, manage this deal from Profile > Admin.");
            UpdateEmi();
        }

        private void OnGalleryChanged(object sender, CurrentItemChangedEventArgs e)
            => GalleryCounter.Text = (Gallery.Position + 1) + " / " + Math.Max(1, images.Count);
        private void OnEmiChanged(object sender, ValueChangedEventArgs e) => UpdateEmi();
        private void UpdateEmi()
        {
            if (deal == null || EmiLabel == null) return;
            int down = (int)Math.Round(DownSlider.Value);
            int months = (int)Math.Round(MonthsSlider.Value);
            decimal markup = Math.Round((decimal)MarkupSlider.Value, 1);
            var r = InstallmentCalculator.Calculate(deal.GroupPrice, down, months, markup);
            EmiLabel.Text = "PKR " + r.Monthly.ToString("N0") + " / month  |  Down " + down +
                "%  |  " + months + " months  |  " + markup + "% (estimate only)";
        }

        private async void OnJoinClicked(object sender, EventArgs e)
        {
            if (deal != null) await Navigation.PushAsync(new JoinConfirmPage(deal));
        }
        private async void OnHeartClicked(object sender, EventArgs e)
        {
            if (deal == null) return;
            bool next = !deal.IsWishlisted;
            deal.IsWishlisted = next; HeartButton.Text = deal.HeartText;
            var (ok, message, _) = next
                ? await ApiClient.Post<MessageDto>("api/my/wishlist/" + dealId, new { })
                : await ApiClient.Delete<MessageDto>("api/my/wishlist/" + dealId);
            if (!ok) { deal.IsWishlisted = !next; HeartButton.Text = deal.HeartText; }
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
        }
        private async void OnShareClicked(object sender, EventArgs e)
        {
            if (deal == null) return;
            await Share.Default.RequestAsync(new ShareTextRequest
            {
                Title = "Join my AutoNexa group",
                Text = deal.ShareText
            });
        }
        private async void OnTermsClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new TermsPage());
        private async void OnPullRefresh(object sender, EventArgs e)
        { await Load(); PullRefresh.IsRefreshing = false; }
    }
}
