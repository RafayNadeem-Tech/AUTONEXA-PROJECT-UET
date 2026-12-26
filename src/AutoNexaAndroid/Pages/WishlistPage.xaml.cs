using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    public partial class WishlistPage : ContentPage
    {
        private readonly ObservableCollection<DealDto> deals = new ObservableCollection<DealDto>();
        private readonly ObservableCollection<CarDto> cars = new ObservableCollection<CarDto>();
        public WishlistPage()
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            DealsList.ItemsSource = deals; CarsList.ItemsSource = cars;
        }
        protected override async void OnAppearing() { base.OnAppearing(); await Load(); }
        private async Task Load()
        {
            var dealsTask = ApiClient.Get<List<DealDto>>("api/my/wishlist");
            var carsTask = ApiClient.Get<List<CarDto>>("api/my/favourite-cars");
            await Task.WhenAll(dealsTask, carsTask);
            deals.Clear(); cars.Clear();
            var (ok, message, dealData) = dealsTask.Result;
            if (dealData != null) foreach (var d in dealData) { d.IsWishlisted = true; deals.Add(d); }
            var (_, _, carData) = carsTask.Result;
            if (carData != null) foreach (var c in carData) { c.IsFavourite = true; cars.Add(c); }
            DealsList.HeightRequest = deals.Count * 330;
            CarsList.HeightRequest = cars.Count * 300;
            EmptyDealsLabel.Text = deals.Count == 0 ? "No saved deals. Tap heart on a deal." : "";
            EmptyCarsLabel.Text = cars.Count == 0 ? "No favourite cars. Tap heart on a car." : "";
            Ui.SetStatus(StatusLabel, ok ? "" : message, StatusKind.Error);
            PullRefresh.IsRefreshing = false;
        }
        private async void OnOpenDealClicked(object sender, EventArgs e)
        {
            if ((sender as Button)?.BindingContext is DealDto deal)
                await Navigation.PushAsync(new DealDetailPage(deal));
        }
        private async void OnRemoveDealClicked(object sender, EventArgs e)
        {
            if ((sender as Button)?.BindingContext is not DealDto deal) return;
            var (ok, message, _) = await ApiClient.Delete<MessageDto>("api/my/wishlist/" + deal.DealId);
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            if (ok) await Load();
        }
        private async void OnOpenCarClicked(object sender, EventArgs e)
        {
            if ((sender as Button)?.BindingContext is CarDto car)
                await Navigation.PushAsync(new CarDetailPage(car));
        }
        private async void OnRemoveCarClicked(object sender, EventArgs e)
        {
            if ((sender as Button)?.BindingContext is not CarDto car) return;
            var (ok, message, _) = await ApiClient.Delete<MessageDto>(
                "api/my/favourite-cars/" + car.VehicleId);
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            if (ok) await Load();
        }
        private async void OnPullRefresh(object sender, EventArgs e) => await Load();
    }
}
