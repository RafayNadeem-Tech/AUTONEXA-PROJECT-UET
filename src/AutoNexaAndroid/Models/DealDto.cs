using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class DealDto : DtoBase
{
    public int DealId { get; set; }
    public int VehicleId { get; set; }
    public string CarName { get; set; }
    public string Make { get; set; }
    public string Model { get; set; }
    public string Variant { get; set; }
    public int Year { get; set; }
    public int EngineCapacityCc { get; set; }
    public string Transmission { get; set; }
    public string FuelType { get; set; }
    public int Seats { get; set; }
    public decimal BasePrice { get; set; }
    public decimal GroupPrice { get; set; }
    public decimal Saving { get; set; }
    public string SavingLabel { get; set; }
    public string DealerName { get; set; }
    public int TargetGroupSize { get; set; }
    public int JoinedCount { get; set; }
    public int SeatsLeft { get; set; }
    public string Status { get; set; }
    public string DeadlineDate { get; set; }
    public decimal? NegotiatedPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal TokenMin { get; set; }
    public decimal TokenMax { get; set; }
    public string VehicleType { get; set; }
    public string City { get; set; }
    public int MainImageId { get; set; }
    public string ImageUrl { get; set; } public string FullImageUrl { get; set; }
    public bool PriceLocked { get; set; }
    private bool isWishlisted;
    public bool IsWishlisted
    {
        get => isWishlisted;
        set { isWishlisted = value; Notify(nameof(IsWishlisted)); Notify(nameof(HeartText)); }
    }
    // JSON sends isWishlisted; keep the heart in sync after load.
    public void RefreshHeart() => Notify(nameof(HeartText));
    public string HeartText => IsWishlisted ? "\u2665" : "\u2661";
    public string PictureUrl => Absolute(ImageUrl);
    public double Progress => TargetGroupSize == 0 ? 0 :
        Math.Min(1.0, (double)JoinedCount / TargetGroupSize);
    public Color ProgressColor => Status == "Cancelled" ? Red
        : SeatsLeft == 0 || Status == "PriceLocked" ? Green
        : DaysLeft <= 3 ? Yellow : Gold;
    public int DaysLeft => DateTime.TryParse(DeadlineDate, out var d)
        ? (d.Date - DateTime.Today).Days : 999;
    public string SpecText => Year + "  |  " + EngineCapacityCc + "cc  |  " + Transmission +
        "  |  " + FuelType + "  |  " + Seats + " seats";
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Featured { get; set; }
    public bool Compact => !Featured;
    public string TrimLine => string.Join("  ·  ", new[] { Year.ToString(), Variant, Transmission }.Where(v => !string.IsNullOrWhiteSpace(v)));
    public string SeatsAvailable => SeatsLeft + (SeatsLeft == 1 ? " seat left" : " seats left");
    public string SavingsBadge => Saving > 0 && BasePrice > 0 ? "−" + (100 * Saving / BasePrice).ToString("0.#") + "%" : "";
    public bool HasSaving => Saving > 0;
    public string JoinedText => JoinedCount + "/" + TargetGroupSize + " Joined";
    public string SlotsText => JoinedCount + " of " + TargetGroupSize + " slots";
    public string ProgressText => JoinedCount + " of " + TargetGroupSize +
        " joined  |  " + SeatsLeft + " seat(s) left";
    public string PriceText => "PKR " + BasePrice.ToString("N0");
    public string GroupPriceOnlyText => "PKR " + GroupPrice.ToString("N0");
    public string SavingOnlyText => Saving > 0
        ? "Save PKR " + Saving.ToString("N0") + " (" + DiscountPercent + "%)"
        : SavingLabel;
    public Color SavingColor => Saving > 0 ? Green : (Saving < 0 ? Red : Yellow);
    public string DeadlineText => DaysLeft < 0 ? "Deadline passed"
        : DaysLeft == 0 ? "Closes today" : "Closes in " + DaysLeft + " day(s)  |  " + DeadlineDate;
    public Color DeadlineColor => Status == "Cancelled" ? Red : DaysLeft <= 3 ? Yellow : Green;
    public string StatusText => Status switch
    {
        "Open" => "Open - joining", "PriceLocked" => "Price locked",
        "Cancelled" => "Cancelled", "Closed" => "Closed", _ => Status
    };
    public Color StatusColor => Status switch
    {
        "Cancelled" => Red, "PriceLocked" => Green, "Open" => Yellow, _ => Gold
    };
    public string TokenText => "Refundable token PKR " + TokenMin.ToString("N0") +
        " to " + TokenMax.ToString("N0") + "  |  Dealer: " + DealerName;
    public string ShareText => "Join my AutoNexa group for " + CarName +
        ". Group price PKR " + GroupPrice.ToString("N0") + ", save PKR " +
        Saving.ToString("N0") + ". " + SeatsLeft + " seat(s) left, deadline " +
        DeadlineDate + ". Admin confirms joins directly; token stays pending, no money marked paid.";
}
