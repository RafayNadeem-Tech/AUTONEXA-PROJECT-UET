using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class CarDto : DtoBase
{
    public int VehicleId { get; set; }
    public string Make { get; set; }
    public string Model { get; set; }
    public string Variant { get; set; }
    public int Year { get; set; }
    public decimal BasePrice { get; set; }
    public decimal GroupPrice { get; set; }
    public decimal Saving { get; set; }
    public string SavingLabel { get; set; }
    public string Colour { get; set; }
    public bool IsAvailable { get; set; }
    public string VehicleType { get; set; }
    public string Transmission { get; set; }
    public int EngineCapacityCc { get; set; }
    public string FuelType { get; set; }
    public int Seats { get; set; }
    public decimal GroupDiscountPercent { get; set; }
    public int EstimatedDeliveryDays { get; set; }
    public int MileageKm { get; set; }
    public string Condition { get; set; }
    public string InspectionStatus { get; set; }
    public string City { get; set; }
    public string PriceSource { get; set; }
    public string PriceDate { get; set; }
    public string Features { get; set; }
    public string ConditionNotes { get; set; }
    public int MainImageId { get; set; }
    public int? OwnerUserId { get; set; }
    public string ApprovalStatus { get; set; }
    public string OwnerName { get; set; }
    public bool IsPendingApproval => ApprovalStatus == "Pending";
    public string ApprovalText => ApprovalStatus switch
    {
        "Pending" => "Pending Admin approval - hidden from buyers",
        "Rejected" => "Rejected by Admin - edit and submit again",
        _ => IsAvailable ? "Approved - visible to buyers" : "Approved - hidden by Admin"
    };
    public Color ApprovalColor => ApprovalStatus switch
    {
        "Pending" => Yellow, "Rejected" => Red, _ => Green
    };
    public string OwnerText => string.IsNullOrWhiteSpace(OwnerName)
        ? "" : "Dealer: " + OwnerName;
    public string ImageUrl { get; set; } public string FullImageUrl { get; set; }
    private bool isFavourite;
    public bool IsFavourite
    {
        get => isFavourite;
        set { isFavourite = value; Notify(nameof(IsFavourite)); Notify(nameof(HeartText)); }
    }
    public string HeartText => IsFavourite ? "\u2665" : "\u2661";
    public string PictureUrl => Absolute(ImageUrl);
    public string ModelName => (Make + " " + Model).Trim();
    public string Overview => string.Join("  ·  ", new[] { Year.ToString(), Variant, EngineText, Transmission, FuelType }.Where(v => !string.IsNullOrWhiteSpace(v)));
    public string ShortSaving => Saving > 0 ? "Save PKR " + Saving.ToString("N0") : SavingText;
    public string Title => (Make + " " + Model + " " + Variant).Trim();
    public string EngineText => EngineCapacityCc + " cc";
    public string SpecText => Year + "  |  " + EngineCapacityCc + "cc  |  " + Transmission +
        "  |  " + FuelType + "  |  " + Seats + " seats";
    public string DetailText => Colour + "  |  " + VehicleType +
        (string.IsNullOrWhiteSpace(City) ? "" : "  |  " + City) +
        (VehicleType == "Used"
            ? "  |  " + MileageKm.ToString("N0") + " km  |  " + Condition
            : "  |  Delivery about " + EstimatedDeliveryDays + " days");
    public string PriceText => "PKR " + BasePrice.ToString("N0");
    public string GroupPriceOnlyText => "PKR " + GroupPrice.ToString("N0");
    public string SavingText => Saving > 0
        ? "Save PKR " + Saving.ToString("N0") + "  |  " + SavingLabel
        : SavingLabel;
    public Color SavingColor => Saving > 0 ? Green : (Saving < 0 ? Red : Yellow);
    public string PriceSourceText => string.IsNullOrWhiteSpace(PriceSource)
        ? "Market price source: not verified yet. Admin must add source + date."
        : "Market price source: " + PriceSource +
          (string.IsNullOrWhiteSpace(PriceDate) ? "" : " (" + PriceDate + ")");
}
