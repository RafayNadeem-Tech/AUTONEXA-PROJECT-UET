using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class QuoteDto : DtoBase
{
    public int QuoteId { get; set; } public int DealerId { get; set; }
    public string DealerName { get; set; } public int DealId { get; set; }
    public string CarName { get; set; } public decimal QuotedPrice { get; set; }
    public decimal DiscountPercent { get; set; } public string ValidUntil { get; set; }
    public int DeliveryDays { get; set; } public string Notes { get; set; }
    public string Status { get; set; }
    public string PriceText => "PKR " + QuotedPrice.ToString("N0") + "  (" + DiscountPercent + "% saving)";
    public string DetailText => DealerName + "  |  " + CarName + "  |  Delivery " + DeliveryDays + " days  |  Valid till " + ValidUntil;
    public string StatusText => "Quote: " + Status + (string.IsNullOrWhiteSpace(Notes) ? "" : "  |  " + Notes);
    public Color StatusColor => Status == "Accepted" ? Green : Status == "Rejected" || Status == "Withdrawn" ? Red : Yellow;
}
