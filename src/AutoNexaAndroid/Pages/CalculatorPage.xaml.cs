using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    public partial class CalculatorPage : ContentPage
    {
        public CalculatorPage() : this(0) { }
        public CalculatorPage(decimal price)
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            PriceEntry.Text = price > 0 ? price.ToString("0") : "";
            Update();
        }
        private void OnChanged(object sender, TextChangedEventArgs e) => Update();
        private void OnSliderChanged(object sender, ValueChangedEventArgs e) => Update();
        private void Update()
        {
            if (MonthlyLabel == null) return;
            if (!decimal.TryParse((PriceEntry.Text ?? "").Trim(), out decimal price))
            {
                MonthlyLabel.Text = "Enter car price";
                BreakdownLabel.Text = "";
                return;
            }
            int down = (int)Math.Round(DownSlider.Value);
            int months = (int)Math.Round(MonthsSlider.Value);
            decimal markup = Math.Round((decimal)MarkupSlider.Value, 1);
            DownLabel.Text = "Down payment: " + down + "%";
            MonthsLabel.Text = "Tenure: " + months + " months";
            MarkupLabel.Text = "Markup: " + markup + "% per year";
            string error = InstallmentCalculator.Validate(price, down, months, markup);
            if (error != "")
            {
                Ui.SetStatus(StatusLabel, error, StatusKind.Warning);
                return;
            }
            Ui.SetStatus(StatusLabel, "");
            var r = InstallmentCalculator.Calculate(price, down, months, markup);
            MonthlyLabel.Text = "PKR " + r.Monthly.ToString("N0") + " / month";
            BreakdownLabel.Text = "Down PKR " + r.DownPayment.ToString("N0") +
                "  |  Loan PKR " + r.Loan.ToString("N0") +
                "\nTotal payable PKR " + r.TotalPayable.ToString("N0") +
                " over " + months + " months";
        }
    }
}
