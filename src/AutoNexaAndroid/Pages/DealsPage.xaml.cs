using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Deals: group progress is the hero. Cache-first, live search, sort.
    public partial class DealsPage : ContentPage
    {
        private readonly ObservableCollection<DealDto> deals = new ObservableCollection<DealDto>();
        private readonly BusyGuard guard = new BusyGuard();
        private CancellationTokenSource debounceCts;
        private string sort = "savingDesc";
        private int page = 1;
        private bool hasMore = true, loadedOnce;

        public DealsPage()
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            Title = LanguageService.T("Deals");
            var firstName = ApiClient.CurrentUser?.FullName?.Trim().Split(' ')[0];
            HeaderTitle.Text = LanguageService.Current == LanguageService.English && !string.IsNullOrWhiteSpace(firstName)
                ? $"Assalam-o-Alaikum, {firstName}" : LanguageService.T("GroupDeals");
            SearchEntry.Placeholder = LanguageService.T("SearchDeals");
            DealsList.ItemsSource = deals;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            _ = AppShell.RefreshUnreadAsync();
            if (!loadedOnce)
            {
                loadedOnce = true;
                var (found, cached, _) = CacheService.Load<List<DealDto>>("deals");
                if (found && cached != null && cached.Count > 0)
                {
                    Replace(cached);
                    Ui.SetStatus(StatusLabel, "Showing saved deals. Refreshing...");
                }
                await LoadAsync(reset: true);
            }
        }

        private async Task LoadAsync(bool reset)
        {
            if (!guard.TryEnter()) return;
            try
            {
                if (reset) { page = 1; hasMore = true; }
                if (deals.Count == 0) SkeletonLayout.IsVisible = true;
                RetryButton.IsVisible = false;
                string query = "api/deals?page=" + page + "&pageSize=20&sort=" + sort +
                    (string.IsNullOrWhiteSpace(SearchEntry.Text) ? ""
                        : "&search=" + Uri.EscapeDataString(SearchEntry.Text.Trim()));
                var (ok, message, data) = await ApiClient.Get<List<DealDto>>(query);
                if (!ok)
                {
                    Ui.SetStatus(StatusLabel,
                        deals.Count > 0 ? "Offline. Showing saved deals. " + message : message,
                        StatusKind.Error);
                    RetryButton.IsVisible = true;
                    return;
                }
                data ??= new List<DealDto>();
                // isWishlisted now comes inside the deals response.
                if (reset) Replace(data); else foreach (var deal in data) deals.Add(deal);
                hasMore = data.Count >= 20;
                if (reset) CacheService.Save("deals", deals.ToList());
                ResultLabel.Text = deals.Count + " group deal(s)";
                Ui.SetStatus(StatusLabel, "");
            }
            finally
            {
                SkeletonLayout.IsVisible = false;
                Refresh.IsRefreshing = false;
                guard.Exit();
            }
        }

        private void Replace(List<DealDto> data)
        {
            deals.Clear();
            foreach (var deal in data) deals.Add(deal);
        }

        private void OnScrolled(object sender, ItemsViewScrolledEventArgs e)
        {
            if (e.VerticalOffset > 80 && HeaderTitle.IsVisible)
                Motion.FadeToggle(HeaderTitle, false);
            else if (e.VerticalOffset < 40 && !HeaderTitle.IsVisible)
                Motion.FadeToggle(HeaderTitle, true);
        }

        private async void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            debounceCts?.Cancel();
            debounceCts = new CancellationTokenSource();
            try { await Task.Delay(350, debounceCts.Token); await LoadAsync(reset: true); }
            catch (TaskCanceledException) { }
        }

        private async void OnSortClicked(object sender, EventArgs e)
        {
            sort = (sender as Button)?.Text switch
            {
                "Closing soon" => "deadline",
                "Seats left" => "seatsLeft",
                _ => "savingDesc"
            };
            await LoadAsync(reset: true);
        }

        private async void OnHeartClicked(object sender, EventArgs e)
        {
            if ((sender as Button)?.BindingContext is not DealDto deal) return;
            bool next = !deal.IsWishlisted;
            deal.IsWishlisted = next;
            var (ok, message, _) = next
                ? await ApiClient.Post<MessageDto>("api/my/wishlist/" + deal.DealId, new { })
                : await ApiClient.Delete<MessageDto>("api/my/wishlist/" + deal.DealId);
            if (!ok) { deal.IsWishlisted = !next; Ui.SetStatus(StatusLabel, message, StatusKind.Error); }
            else Ui.SetStatus(StatusLabel, message, StatusKind.Success);
        }

        private async void OnDealSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is DealDto deal)
            {
                ((CollectionView)sender).SelectedItem = null;
                await Navigation.PushAsync(new DealDetailPage(deal));
            }
        }

        private async void OnJoinGroupClicked(object sender, EventArgs e)
        {
            if ((sender as Button)?.BindingContext is DealDto deal)
                await Navigation.PushAsync(new DealDetailPage(deal));
        }

        private async void OnWishlistClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new WishlistPage());
        private async void OnSeeCarsClicked(object sender, EventArgs e)
        {
            if (Shell.Current != null) await Shell.Current.GoToAsync("//CarsPage");
        }
        private async void OnRefreshing(object sender, EventArgs e) => await LoadAsync(reset: true);
        private async void OnRetryClicked(object sender, EventArgs e) => await LoadAsync(reset: true);
        private async void OnLoadMore(object sender, EventArgs e)
        {
            if (!hasMore || guard.IsBusy) return;
            page++; await LoadAsync(reset: false);
        }
    }
}
