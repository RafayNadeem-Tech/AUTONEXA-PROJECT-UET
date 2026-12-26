using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Controls.Shapes;

namespace AutoNexaAndroid.Pages
{
    // Compare 2-3 cars in ONE symmetrical table:
    // - first column = row name, then one EQUAL column per car
    // - every value sits in the same row, centred, same cell height
    // - green + "Best" marks the better value, price/saving stand out
    // - 3 cars scroll sideways together; rows never break apart
    public partial class ComparePage : ContentPage
    {
        private const double LabelWidth = 118;
        private const double CarWidth = 152;

        public ComparePage() { InitializeComponent(); Ui.ApplyLanguage(this); }
        protected override async void OnAppearing() { base.OnAppearing(); await Load(); }

        // Code-built table: every cell/label is theme-BOUND, never a
        // one-time colour, so switching theme cannot strand it.
        private static (string Light, string Dark) CellBg(bool header, bool label, bool best)
        {
            if (best) return ("#E2F2E4", "#17351F");
            if (header) return ("#F3E5AB", "#26221A");
            if (label) return ("#F5F5F0", "#1A1C23");
            return ("#FFFFFF", "#0D0E12");
        }

        private Border Cell(View content, bool header = false,
            bool label = false, bool best = false)
        {
            var (light, dark) = CellBg(header, label, best);
            var border = new Border
            {
                StrokeThickness = 0.5,
                StrokeShape = new RoundRectangle { CornerRadius = 0 },
                Padding = new Thickness(8, 7),
                Content = content
            };
            border.SetAppThemeColor(Border.BackgroundColorProperty,
                Color.FromArgb(light), Color.FromArgb(dark));
            border.SetBinding(Border.StrokeProperty, new AppThemeBinding
            {
                Light = new SolidColorBrush(Color.FromArgb("#E3D29A")),
                Dark = new SolidColorBrush(Color.FromArgb("#3E4352"))
            });
            return border;
        }

        // Semantic text kinds so gold/green also flip with theme.
        private enum Ink { Primary, Gold, Green }
        private static Label Text(string text, double size = 13, bool bold = false,
            Ink ink = Ink.Primary, bool centre = true)
        {
            var label = new Label
            {
                Text = text,
                FontFamily = "sans-serif",
                FontSize = size,
                FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None,
                HorizontalTextAlignment = centre ? TextAlignment.Center : TextAlignment.Start,
                VerticalTextAlignment = TextAlignment.Center,
                LineBreakMode = LineBreakMode.WordWrap,
                MaxLines = 3
            };
            (string light, string dark) = ink switch
            {
                Ink.Gold => ("#8A6D14", "#E8D4A2"),
                Ink.Green => ("#1E6B2E", "#7BC47F"),
                _ => ("#111111", "#EAECEF")
            };
            label.SetAppThemeColor(Label.TextColorProperty,
                Color.FromArgb(light), Color.FromArgb(dark));
            return label;
        }

        private async Task Load()
        {
            var ids = CompareStore.Ids();
            CompareGrid.Children.Clear();
            CompareGrid.ColumnDefinitions.Clear();
            CompareGrid.RowDefinitions.Clear();
            VerdictLabel.Text = "";
            if (ids.Count < 2)
            {
                Ui.SetStatus(StatusLabel,
                    "Choose 2 or 3 cars to compare. Tap + Compare on Cars screen. Chosen: " + ids.Count,
                    StatusKind.Warning);
                return;
            }
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
            var cars = new List<CarDto>();
            foreach (int id in ids)
            {
                var (ok, _, car) = await ApiClient.Get<CarDto>("api/cars/" + id);
                if (ok && car != null) cars.Add(car);
            }
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false;
            if (cars.Count < 2)
            {
                Ui.SetStatus(StatusLabel,
                    "Could not load compare cars. Check backend, then reopen this screen.",
                    StatusKind.Error);
                return;
            }
            Ui.SetStatus(StatusLabel, "");
            // One small request per compared car, not 50 deals (P-Med-4).
            var dealByCar = new Dictionary<int, DealDto>();
            foreach (var car in cars)
            {
                var (_, _, carDeals) = await ApiClient.Get<List<DealDto>>(
                    "api/cars/" + car.VehicleId + "/deals?pageSize=20");
                var best = carDeals?.Where(d => d.Status == "Open")
                    .OrderBy(d => d.DeadlineDate).FirstOrDefault();
                if (best != null) dealByCar[car.VehicleId] = best;
            }
            DealDto DealFor(CarDto car) =>
                dealByCar.TryGetValue(car.VehicleId, out var found) ? found : null;

            // Symmetrical columns: fixed label column + equal car columns.
            CompareGrid.ColumnDefinitions.Add(
                new ColumnDefinition(new GridLength(LabelWidth)));
            foreach (var _ in cars)
                CompareGrid.ColumnDefinitions.Add(
                    new ColumnDefinition(new GridLength(CarWidth)));

            int row = 0;
            void Place(View view, int column)
            {
                Grid.SetRow(view, row);
                Grid.SetColumn(view, column);
                CompareGrid.Children.Add(view);
            }
            void NewRow(double height)
                => CompareGrid.RowDefinitions.Add(
                    new RowDefinition(new GridLength(height)));

            // Header: picture + name + group price, same for every car.
            NewRow(172);
            Place(Cell(Text("Car", 13, true, Ink.Gold), header: true, label: true), 0);
            for (int i = 0; i < cars.Count; i++)
            {
                var stack = new VerticalStackLayout { Spacing = 4 };
                var picture = new Image
                {
                    Source = cars[i].PictureUrl,
                    HeightRequest = 84,
                    Aspect = Aspect.AspectFill
                };
                SemanticProperties.SetDescription(picture, cars[i].Title);
                stack.Children.Add(picture);
                stack.Children.Add(Text(cars[i].Title, 14, true));
                stack.Children.Add(Text(cars[i].GroupPriceOnlyText, 15, true, Ink.Gold));
                Place(Cell(stack, header: true), i + 1);
            }
            row++;

            void Section(string title)
            {
                NewRow(34);
                var cell = Cell(Text(title, 12, true, Ink.Gold, centre: false),
                    header: true);
                Grid.SetColumnSpan(cell, cars.Count + 1);
                Place(cell, 0);
                row++;
            }

            void AddRow(string label, string meaning, Func<CarDto, string> value,
                Func<List<CarDto>, CarDto> winner = null,
                bool price = false, bool saving = false)
            {
                NewRow(price || saving ? 64 : 54);
                var labelStack = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center };
                labelStack.Children.Add(Text(label, 12, true, centre: false));
                labelStack.Children.Add(Text(meaning, 10, false, centre: false));
                Place(Cell(labelStack, label: true), 0);
                CarDto best = winner?.Invoke(cars);
                // Tie = no winner mark, so "Best" always means really better.
                if (best != null && winner != null &&
                    cars.Count(c => value(c) == value(best)) > 1)
                    best = null;
                for (int i = 0; i < cars.Count; i++)
                {
                    bool isBest = best != null && best.VehicleId == cars[i].VehicleId;
                    var stack = new VerticalStackLayout
                    {
                        Spacing = 1,
                        VerticalOptions = LayoutOptions.Center
                    };
                    stack.Children.Add(Text(value(cars[i]),
                        price ? 15 : 13,
                        bold: isBest || price,
                        ink: saving || isBest ? Ink.Green
                            : price ? Ink.Gold : Ink.Primary));
                    if (isBest)
                        stack.Children.Add(Text("Best", 11, true, Ink.Green));
                    Place(Cell(stack, best: isBest), i + 1);
                }
                row++;
            }

            Section("Price and saving");
            AddRow("Market price", "normal price alone", c => c.PriceText);
            AddRow("Group price", "price with group", c => c.GroupPriceOnlyText,
                list => list.OrderBy(c => c.GroupPrice).First(), price: true);
            AddRow("You save", "money you keep", c => "PKR " + c.Saving.ToString("N0"),
                list => list.OrderByDescending(c => c.Saving).First(), saving: true);
            AddRow("Saving %", "saving in percent",
                c => c.BasePrice > 0 ? (c.Saving / c.BasePrice * 100).ToString("0.0") + "%" : "-",
                list => list.OrderByDescending(c => c.BasePrice > 0 ? c.Saving / c.BasePrice : 0).First(),
                saving: true);
            AddRow("Token to book seat", "pay first, refundable",
                c => DealFor(c) == null ? "No open deal" : "PKR " + DealFor(c).TokenMin.ToString("N0") + " - " + DealFor(c).TokenMax.ToString("N0"));

            Section("Group deal");
            AddRow("Seats left", "places still open",
                c => DealFor(c) == null ? "No open deal" : DealFor(c).SeatsLeft + " seats left",
                list => list.Where(c => DealFor(c) != null).OrderByDescending(c => DealFor(c).SeatsLeft).FirstOrDefault());
            AddRow("Last date to join", "join before this date",
                c => DealFor(c) == null ? "No open deal" : DealFor(c).DeadlineDate);

            Section("Car details");
            AddRow("Model year", "car year", c => c.Year.ToString(),
                list => list.OrderByDescending(c => c.Year).First());
            AddRow("Fuel", "petrol or diesel", c => c.FuelType);
            AddRow("Gear", "manual or auto", c => c.Transmission);
            AddRow("Engine", "engine power size", c => c.EngineCapacityCc + " cc",
                list => list.OrderByDescending(c => c.EngineCapacityCc).First());
            AddRow("City", "car city", c => string.IsNullOrWhiteSpace(c.City) ? "-" : c.City);
            AddRow("Delivery", "wait after booking", c => "About " + c.EstimatedDeliveryDays + " days",
                list => list.OrderBy(c => c.EstimatedDeliveryDays).First());
            if (cars.Any(c => c.VehicleType == "Used"))
            {
                AddRow("Mileage", "km already driven", c => c.VehicleType == "Used"
                        ? c.MileageKm.ToString("N0") + " km" : "-",
                    list => list.Where(c => c.VehicleType == "Used")
                        .OrderBy(c => c.MileageKm).FirstOrDefault());
                AddRow("Condition", "car condition", c => string.IsNullOrWhiteSpace(c.Condition)
                    ? "-" : c.Condition);
            }

            var ordered = cars.OrderBy(c => c.GroupPrice).ToList();
            var cheapest = ordered[0];
            var biggestSaving = cars.OrderByDescending(c => c.Saving).First();
            if (ordered.Count > 1 && ordered[1].GroupPrice > cheapest.GroupPrice)
            {
                decimal diff = ordered[1].GroupPrice - cheapest.GroupPrice;
                VerdictLabel.Text = cheapest.Title + " is cheaper by PKR " +
                    diff.ToString("N0") + ". You save more with " +
                    biggestSaving.Title + " (PKR " +
                    biggestSaving.Saving.ToString("N0") + ").";
            }
            else
            {
                VerdictLabel.Text = "The cheapest cars have the same group price. Biggest saving is with " +
                    biggestSaving.Title + " (PKR " +
                    biggestSaving.Saving.ToString("N0") + ").";
            }
        }

        private async void OnClearClicked(object sender, EventArgs e)
        {
            CompareStore.Clear();
            await Load();
        }
    }
}
