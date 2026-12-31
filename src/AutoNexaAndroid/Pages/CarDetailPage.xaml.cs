using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Car detail: swipe gallery + counter, price hierarchy, inspection,
    // EMI sliders, group deals, sticky See Group Deals bar.
    public partial class CarDetailPage : ContentPage
    {
        private readonly int vehicleId;
        private CarDto car;
        private readonly ObservableCollection<CarImageDto> images = new ObservableCollection<CarImageDto>();
        private readonly ObservableCollection<DealDto> deals = new ObservableCollection<DealDto>();
        private bool loaded;

        public CarDetailPage(CarDto carDto) : this(carDto?.VehicleId ?? 0) { car = carDto; }
        public CarDetailPage(int vehicleId)
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            this.vehicleId = vehicleId;
            Gallery.ItemsSource = images;
            DealsList.ItemsSource = deals;
            if (car != null) ShowCar(car);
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
                var carTask = ApiClient.Get<CarDto>("api/cars/" + vehicleId);
                var imgTask = ApiClient.Get<List<CarImageDto>>("api/cars/" + vehicleId + "/images");
                var inspTask = ApiClient.Get<InspectionDto>("api/cars/" + vehicleId + "/inspection");
                var dealsTask = ApiClient.Get<List<DealDto>>(
                    "api/cars/" + vehicleId + "/deals?pageSize=20");
                await Task.WhenAll(carTask, imgTask, inspTask, dealsTask);
                var (ok, message, fresh) = carTask.Result;
                if (!ok || fresh == null)
                {
                    Ui.SetStatus(StatusLabel, message, StatusKind.Error);
                    return;
                }
                car = fresh; ShowCar(car);
                images.Clear();
                var (_, _, imgs) = imgTask.Result;
                if (imgs != null && imgs.Count > 0)
                    foreach (var img in imgs) images.Add(img);
                else
                    images.Add(new CarImageDto { ImageUrl = "" });
                UpdateCounter(0);
                var (_, _, inspection) = inspTask.Result;
                InspectionLabel.Text = inspection == null
                    ? "No inspection report yet for this car." : inspection.DetailText;
                deals.Clear();
                var (_, _, carDeals) = dealsTask.Result;
                if (carDeals != null)
                    foreach (var deal in carDeals) deals.Add(deal);
                EmptyLabel.Text = deals.Count == 0
                    ? "No group deal for this car yet. Save it as favourite and check alerts."
                    : "";
                DealsList.HeightRequest = Math.Max(0, deals.Count * 210);
            }
            finally { LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false; }
        }

        private void ShowCar(CarDto c)
        {
            Title = c.Title;
            TitleLabel.Text = c.Title;
            SpecLabel.Text = c.SpecText;
            DetailLabel.Text = c.DetailText;
            PriceLabel.Text = "Single car price " + c.PriceText;
            GroupPriceLabel.Text = "Group price " + c.GroupPriceOnlyText;
            SavingLabel.Text = c.SavingText;
            SavingLabel.TextColor = c.SavingColor;
            ThemeService.RegisterWeak(this, () =>
            { if (car != null) { SavingLabel.TextColor = car.SavingColor; StickySavingLabel.TextColor = car.SavingColor; } });
            PriceSourceLabel.Text = c.PriceSourceText;
            FeaturesLabel.Text = string.IsNullOrWhiteSpace(c.Features)
                ? "Admin has not added features yet." : c.Features;
            ConditionLabel.Text = string.IsNullOrWhiteSpace(c.ConditionNotes)
                ? (c.VehicleType == "Used" ? "Condition: " + c.Condition : "Used car. Inspection is important before buying.")
                : c.ConditionNotes;
            HeartButton.Text = c.HeartText;
            StickyPriceLabel.Text = c.PriceText + " single price";
            StickySavingLabel.Text = c.SavingText;
            StickySavingLabel.TextColor = c.SavingColor;
            UpdateEmi();
        }

        private void UpdateCounter(int index)
            => GalleryCounter.Text = images.Count == 0 ? "" : (index + 1) + " / " + images.Count;
        private void OnGalleryChanged(object sender, CurrentItemChangedEventArgs e)
            => UpdateCounter(Gallery.Position);

        private void OnEmiChanged(object sender, ValueChangedEventArgs e) => UpdateEmi();
        private void UpdateEmi()
        {
            if (car == null || EmiLabel == null) return;
            int down = (int)Math.Round(DownSlider.Value);
            int months = (int)Math.Round(MonthsSlider.Value);
            decimal markup = Math.Round((decimal)MarkupSlider.Value, 1);
            var result = InstallmentCalculator.Calculate(car.GroupPrice, down, months, markup);
            EmiLabel.Text = "PKR " + result.Monthly.ToString("N0") + " / month" +
                "  |  Down " + down + "% (PKR " + result.DownPayment.ToString("N0") + ")" +
                "  |  " + months + " months  |  " + markup + "%";
        }

        private async void OnHeartClicked(object sender, EventArgs e)
        {
            if (car == null) return;
            bool next = !car.IsFavourite;
            car.IsFavourite = next; HeartButton.Text = car.HeartText;
            var (ok, message, _) = next
                ? await ApiClient.Post<MessageDto>("api/my/favourite-cars/" + vehicleId, new { })
                : await ApiClient.Delete<MessageDto>("api/my/favourite-cars/" + vehicleId);
            if (!ok) { car.IsFavourite = !next; HeartButton.Text = car.HeartText; }
            Ui.SetStatus(StatusLabel, ok ? (next ? "Saved to favourites." : "Removed from favourites.") : message,
                ok ? StatusKind.Success : StatusKind.Error);
        }

        private async void OnPullRefresh(object sender, EventArgs e)
        { await Load(); PullRefresh.IsRefreshing = false; }
        private async void OnCalculatorClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new CalculatorPage(car?.GroupPrice ?? 0));
        private async void OnCompareClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new ComparePage());
        private async void OnOpenDealClicked(object sender, EventArgs e)
        {
            int dealId = (int)((Button)sender).CommandParameter;
            await Navigation.PushAsync(new DealDetailPage(dealId));
        }
        private async void OnEnquireSingleClicked(object sender, EventArgs e)
        {
            if (car == null) return;
            var (ok, message, _) = await ApiClient.Post<MessageDto>("api/my/tickets", new
            {
                subject = "Single car enquiry: " + car.Title,
                message = "I want to buy this single car. Car ID " + vehicleId +
                    ", price " + car.PriceText + ". Please contact me. " +
                    "I understand inspection and documents must be checked before buying.",
                category = "General"
            });
            Ui.SetStatus(StatusLabel, ok
                ? "Enquiry sent. Admin/dealer will contact you. No money is paid in the app for a single car."
                : message, ok ? StatusKind.Success : StatusKind.Error);
        }
    }
}
