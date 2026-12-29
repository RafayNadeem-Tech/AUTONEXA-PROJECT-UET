using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Cars: collapsing header, live search (debounce), chips, filters,
    // sort, heart favourites, compare picks, saved search, cache-first.
    public partial class CarsPage : ContentPage
    {
        private readonly ObservableCollection<CarDto> cars = new ObservableCollection<CarDto>();
        private readonly BusyGuard guard = new BusyGuard();
        private CancellationTokenSource loadCts;
        private CancellationTokenSource debounceCts;
        private string typeFilter = "";
        private string makeFilter = "", fuelFilter = "", transFilter = "", sort = "savingDesc";
        private decimal? minPrice, maxPrice;
        private int? minYear, maxYear;
        private int page = 1;
        private bool hasMore = true, loadedOnce;

        public CarsPage()
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            Title = LanguageService.T("Cars");
            HeaderTitle.Text = LanguageService.IsUrdu ? LanguageService.T("Cars") : "Explore cars";
            SearchEntry.Placeholder = LanguageService.T("SearchCars");
            CarsList.ItemsSource = cars;
            UpdateCompareButton();
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            UpdateCompareButton();
            if (!loadedOnce)
            {
                loadedOnce = true;
                var (found, cached, saved) = CacheService.Load<List<CarDto>>("cars");
                if (found && cached != null && cached.Count > 0)
                {
                    Replace(cached);
                    Ui.SetStatus(StatusLabel, "Showing saved list. Refreshing...");
                }
                await LoadAsync(reset: true);
            }
        }

        private string Query()
        {
            var parts = new List<string> { "page=" + page, "pageSize=20", "sort=" + sort };
            void Add(string key, string value)
            {
                if (!string.IsNullOrWhiteSpace(value))
                    parts.Add(key + "=" + Uri.EscapeDataString(value));
            }
            Add("search", SearchEntry.Text); Add("type", typeFilter);
            Add("make", makeFilter); Add("fuel", fuelFilter); Add("transmission", transFilter);
            if (minPrice.HasValue) parts.Add("minPrice=" + minPrice.Value);
            if (maxPrice.HasValue) parts.Add("maxPrice=" + maxPrice.Value);
            if (minYear.HasValue) parts.Add("minYear=" + minYear.Value);
            if (maxYear.HasValue) parts.Add("maxYear=" + maxYear.Value);
            return "api/cars?" + string.Join("&", parts);
        }

        private async Task LoadAsync(bool reset)
        {
            if (!guard.TryEnter()) return;
            loadCts?.Cancel();
            loadCts = new CancellationTokenSource();
            try
            {
                if (reset) { page = 1; hasMore = true; }
                if (cars.Count == 0) SkeletonLayout.IsVisible = true;
                RetryButton.IsVisible = false;
                var (ok, message, data) = await ApiClient.Get<List<CarDto>>(Query(), loadCts.Token);
                if (loadCts.IsCancellationRequested) return;
                if (!ok)
                {
                    Ui.SetStatus(StatusLabel,
                        cars.Count > 0 ? "Offline. Showing saved list. " + message : message,
                        StatusKind.Error);
                    RetryButton.IsVisible = true;
                    return;
                }
                data ??= new List<CarDto>();
                // isFavourite now comes inside the cars response (P-Med-4):
                // no extra favourite-ids request per page.
                if (reset) Replace(data); else foreach (var car in data) cars.Add(car);
                hasMore = data.Count >= 20;
                if (reset) CacheService.Save("cars", cars.ToList());
                ResultLabel.Text = cars.Count + " car(s)" + (hasMore ? " - scroll for more" : "");
                Ui.SetStatus(StatusLabel, "");
            }
            finally
            {
                SkeletonLayout.IsVisible = false;
                Refresh.IsRefreshing = false;
                guard.Exit();
            }
        }

        private void Replace(List<CarDto> data)
        {
            cars.Clear();
            foreach (var car in data) cars.Add(car);
        }

        private void OnScrolled(object sender, ItemsViewScrolledEventArgs e)
        {
            // Collapse header: title row hides, search stays. Auto row
            // shrinks naturally; hysteresis stops flicker at boundary.
            double offset = e.VerticalOffset;
            if (offset > 80 && HeaderTitle.IsVisible)
            { Motion.FadeToggle(HeaderTitle, false); Motion.FadeToggle(CompareButton, false); }
            else if (offset < 40 && !HeaderTitle.IsVisible)
            { Motion.FadeToggle(HeaderTitle, true); Motion.FadeToggle(CompareButton, true); }
        }

        private async void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            debounceCts?.Cancel();
            debounceCts = new CancellationTokenSource();
            try
            {
                await Task.Delay(350, debounceCts.Token);
                await LoadAsync(reset: true);
            }
            catch (TaskCanceledException) { }
        }

        private async void OnTypeChipClicked(object sender, EventArgs e)
        {
            string text = (sender as Button)?.Text ?? "All";
            typeFilter = text == "All" ? "" : text;
            ChipAll.Style = (Style)Application.Current.Resources[text == "All" ? "ChipSelectedButton" : "ChipButton"];
            ChipNew.Style = (Style)Application.Current.Resources[text == "New" ? "ChipSelectedButton" : "ChipButton"];
            ChipUsed.Style = (Style)Application.Current.Resources[text == "Used" ? "ChipSelectedButton" : "ChipButton"];
            await LoadAsync(reset: true);
        }

        private async void OnFiltersClicked(object sender, EventArgs e)
        {
            string make = await DisplayActionSheetAsync("Make", "Cancel", null,
                "All makes", "Suzuki", "Honda", "Toyota", "Kia", "Hyundai");
            if (make == null || make == "Cancel") return;
            makeFilter = make == "All makes" ? "" : make;
            string fuel = await DisplayActionSheetAsync("Fuel", "Cancel", null,
                "All fuel", "Petrol", "Diesel", "Hybrid", "Electric");
            if (fuel == null || fuel == "Cancel") return;
            fuelFilter = fuel == "All fuel" ? "" : fuel;
            string trans = await DisplayActionSheetAsync("Transmission", "Cancel", null,
                "All", "Automatic", "Manual");
            if (trans == null || trans == "Cancel") return;
            transFilter = trans == "All" ? "" : trans;
            string budget = await DisplayActionSheetAsync("Budget", "Cancel", null,
                "Any budget", "Under 40 lakh", "40-60 lakh", "60-90 lakh", "90 lakh+");
            if (budget == null || budget == "Cancel") return;
            (minPrice, maxPrice) = budget switch
            {
                "Under 40 lakh" => ((decimal?)null, (decimal?)4000000),
                "40-60 lakh" => ((decimal?)4000000, (decimal?)6000000),
                "60-90 lakh" => ((decimal?)6000000, (decimal?)9000000),
                "90 lakh+" => ((decimal?)9000000, (decimal?)null),
                _ => ((decimal?)null, (decimal?)null)
            };
            string year = await DisplayActionSheetAsync("Year", "Cancel", null,
                "Any year", "2024 or newer", "2020 or newer", "Before 2020");
            if (year == null || year == "Cancel") return;
            (minYear, maxYear) = year switch
            {
                "2024 or newer" => ((int?)2024, (int?)null),
                "2020 or newer" => ((int?)2020, (int?)null),
                "Before 2020" => ((int?)null, (int?)2019),
                _ => ((int?)null, (int?)null)
            };
            await LoadAsync(reset: true);
        }

        private async void OnSortClicked(object sender, EventArgs e)
        {
            string choice = await DisplayActionSheetAsync("Sort cars", "Cancel", null,
                "Best saving", "Price low to high", "Price high to low", "Newest year");
            sort = choice switch
            {
                "Price low to high" => "priceAsc",
                "Price high to low" => "priceDesc",
                "Newest year" => "yearDesc",
                "Best saving" => "savingDesc",
                _ => sort
            };
            if (choice != null && choice != "Cancel") await LoadAsync(reset: true);
        }

        private async void OnSaveSearchClicked(object sender, EventArgs e)
        {
            string name = await DisplayPromptAsync("Save search", "Name for this search",
                "Save", "Cancel", "For example: Corolla automatic");
            if (string.IsNullOrWhiteSpace(name)) return;
            string filters = System.Text.Json.JsonSerializer.Serialize(new
            {
                type = typeFilter, make = makeFilter, fuel = fuelFilter,
                transmission = transFilter, sort, minPrice, maxPrice, minYear, maxYear
            });
            var (ok, message, _) = await ApiClient.Post<MessageDto>("api/my/saved-searches",
                new { name, queryText = SearchEntry.Text ?? "", filtersJson = filters });
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
        }

        private async void OnSavedSearchClicked(object sender, EventArgs e)
        {
            var (ok, message, data) = await ApiClient.Get<List<SavedSearchDto>>("api/my/saved-searches");
            if (!ok || data == null || data.Count == 0)
            {
                Ui.SetStatus(StatusLabel, ok ? "No saved searches yet." : message,
                    StatusKind.Warning);
                return;
            }
            string choice = await DisplayActionSheetAsync("Saved searches", "Cancel", null,
                data.Select(s => s.Name).ToArray());
            var picked = data.FirstOrDefault(s => s.Name == choice);
            if (picked == null) return;
            SearchEntry.Text = picked.QueryText;
            await LoadAsync(reset: true);
        }

        private async void OnClearFiltersClicked(object sender, EventArgs e)
        {
            typeFilter = makeFilter = fuelFilter = transFilter = "";
            minPrice = maxPrice = null; minYear = maxYear = null;
            SearchEntry.Text = "";
            await LoadAsync(reset: true);
        }

        private async void OnHeartClicked(object sender, EventArgs e)
        {
            if ((sender as Button)?.BindingContext is not CarDto car) return;
            bool next = !car.IsFavourite;
            car.IsFavourite = next; // instant feedback
            var (ok, message, _) = next
                ? await ApiClient.Post<MessageDto>("api/my/favourite-cars/" + car.VehicleId, new { })
                : await ApiClient.Delete<MessageDto>("api/my/favourite-cars/" + car.VehicleId);
            if (!ok)
            {
                car.IsFavourite = !next;
                Ui.SetStatus(StatusLabel, message, StatusKind.Error);
            }
        }

        private void OnAddCompareClicked(object sender, EventArgs e)
        {
            if ((sender as Button)?.BindingContext is not CarDto car) return;
            Ui.SetStatus(StatusLabel, CompareStore.Toggle(car.VehicleId), StatusKind.Success);
            UpdateCompareButton();
        }

        private void UpdateCompareButton()
            => CompareButton.Text = "Compare (" + CompareStore.Ids().Count + ")";

        private async void OnCompareClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new ComparePage());

        private async void OnCarSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is CarDto car)
            {
                ((CollectionView)sender).SelectedItem = null;
                await Navigation.PushAsync(new CarDetailPage(car));
            }
        }

        private async void OnRefreshing(object sender, EventArgs e) => await LoadAsync(reset: true);
        private async void OnRetryClicked(object sender, EventArgs e) => await LoadAsync(reset: true);
        private async void OnLoadMore(object sender, EventArgs e)
        {
            if (!hasMore || guard.IsBusy) return;
            page++;
            await LoadAsync(reset: false);
        }
    }
}
