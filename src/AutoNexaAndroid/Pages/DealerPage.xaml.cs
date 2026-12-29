using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;
namespace AutoNexaAndroid.Pages
{
    public partial class DealerPage : ContentPage
    {
        private readonly ObservableCollection<CarDto> myCars = new ObservableCollection<CarDto>();
        private readonly ObservableCollection<DealDto> deals = new ObservableCollection<DealDto>();
        private readonly ObservableCollection<QuoteDto> quotes = new ObservableCollection<QuoteDto>();
        private readonly ObservableCollection<DealerBookingDto> bookings =
            new ObservableCollection<DealerBookingDto>();
        public DealerPage()
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            MyCarsList.ItemsSource = myCars;
            DealsList.ItemsSource = deals; QuotesList.ItemsSource = quotes;
            BookingsList.ItemsSource = bookings;
        }
        protected override async void OnAppearing() { base.OnAppearing(); await Load(); }
        private async Task Load()
        {
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
            var myCarsTask = ApiClient.Get<List<CarDto>>("api/dealer/cars");
            var dealsTask = ApiClient.Get<List<DealDto>>("api/deals?pageSize=50&sort=deadline");
            var quotesTask = ApiClient.Get<List<QuoteDto>>("api/quotes");
            var bookingsTask = ApiClient.Get<List<DealerBookingDto>>("api/dealer/bookings");
            await Task.WhenAll(myCarsTask, dealsTask, quotesTask, bookingsTask);
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false;
            PullRefresh.IsRefreshing = false;
            myCars.Clear(); deals.Clear(); quotes.Clear(); bookings.Clear();
            var (carsOk, carsMessage, myCarData) = myCarsTask.Result;
            if (myCarData != null) foreach (var car in myCarData) myCars.Add(car);
            var (ok, message, dealData) = dealsTask.Result;
            if (dealData != null)
                foreach (var deal in dealData.Where(d => d.Status == "Open")) deals.Add(deal);
            var (quotesOk, quotesMessage, quoteData) = quotesTask.Result;
            if (quoteData != null) foreach (var quote in quoteData) quotes.Add(quote);
            var (bookingsOk, bookingsMessage, bookingData) = bookingsTask.Result;
            if (bookingData != null) foreach (var booking in bookingData) bookings.Add(booking);
            MyCarsList.HeightRequest = Math.Max(60, myCars.Count * 360);
            DealsList.HeightRequest = deals.Count * 300;
            QuotesList.HeightRequest = quotes.Count * 170;
            BookingsList.HeightRequest = bookings.Count * 90;
            Ui.SetStatus(StatusLabel, !ok ? message : !carsOk ? carsMessage :
                !quotesOk ? quotesMessage : !bookingsOk ? bookingsMessage : "", StatusKind.Error);
        }
        private async void OnQuoteClicked(object sender, EventArgs e)
        {
            if ((sender as Button)?.BindingContext is DealDto deal)
                await Navigation.PushAsync(new QuotePage(deal));
        }
        private async void OnEditQuoteClicked(object sender, EventArgs e)
        {
            if ((sender as Button)?.BindingContext is not QuoteDto quote) return;
            var deal = deals.FirstOrDefault(d => d.DealId == quote.DealId);
            if (deal == null)
            {
                var (_, _, fresh) = await ApiClient.Get<DealDto>("api/deals/" + quote.DealId);
                deal = fresh;
            }
            if (deal != null) await Navigation.PushAsync(new QuotePage(deal, quote));
        }
        private async void OnAddCarClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new AdminCarEditPage(null, dealerMode: true));
        private async void OnEditMyCarClicked(object sender, EventArgs e)
        {
            if ((sender as Button)?.BindingContext is CarDto car)
                await Navigation.PushAsync(new AdminCarEditPage(car, dealerMode: true));
        }
        private async void OnPullRefresh(object sender, EventArgs e) => await Load();
    }
}
