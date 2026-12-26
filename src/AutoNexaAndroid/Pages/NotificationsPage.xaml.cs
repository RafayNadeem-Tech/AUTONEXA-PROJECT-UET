using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Alerts: unread badge, type colour, Today/Earlier, tap opens deal/bookings.
    public partial class NotificationsPage : ContentPage
    {
        private readonly ObservableCollection<NotificationDto> items =
            new ObservableCollection<NotificationDto>();
        private readonly BusyGuard guard = new BusyGuard();
        private int page = 1;
        private bool hasMore = true;

        public NotificationsPage()
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            Title = LanguageService.T("Alerts");
            HeaderTitle.Text = LanguageService.T("Alerts");
            NotificationsList.ItemsSource = items;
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
                if (items.Count == 0) SkeletonLayout.IsVisible = true;
                RetryButton.IsVisible = false;
                var (ok, message, data) = await ApiClient.Get<List<NotificationDto>>(
                    "api/my/notifications?page=" + page + "&pageSize=30");
                if (!ok)
                {
                    Ui.SetStatus(StatusLabel, message, StatusKind.Error);
                    RetryButton.IsVisible = true;
                    return;
                }
                data ??= new List<NotificationDto>();
                if (reset) items.Clear();
                foreach (var item in data) items.Add(item);
                hasMore = data.Count >= 30;
                Ui.SetStatus(StatusLabel, "");
                _ = AppShell.RefreshUnreadAsync();
            }
            finally
            {
                SkeletonLayout.IsVisible = false;
                PullRefresh.IsRefreshing = false;
                guard.Exit();
            }
        }

        private async void OnNotificationSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is not NotificationDto item) return;
            ((CollectionView)sender).SelectedItem = null;
            if (!item.IsRead)
            {
                item.IsRead = true;
                // Update in place, no full reload.
                int index = items.IndexOf(item);
                if (index >= 0) { items.RemoveAt(index); items.Insert(index, item); }
                await ApiClient.Post<MessageDto>(
                    "api/my/notifications/" + item.NotificationId + "/read", new { });
                _ = AppShell.RefreshUnreadAsync();
            }
            if (item.RelatedDealId.HasValue)
                await Navigation.PushAsync(new DealDetailPage(item.RelatedDealId.Value));
            else if (item.RelatedBookingId.HasValue && Shell.Current != null)
                await Shell.Current.GoToAsync("//MyBookingsPage");
        }

        private async void OnMarkAllClicked(object sender, EventArgs e)
        {
            var (ok, message, _) = await ApiClient.Post<MessageDto>(
                "api/my/notifications/read-all", new { });
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            if (ok)
            {
                foreach (var item in items) item.IsRead = true;
                var copy = items.ToList(); items.Clear();
                foreach (var item in copy) items.Add(item);
                _ = AppShell.RefreshUnreadAsync();
            }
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
