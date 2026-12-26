using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class NotificationDto : DtoBase
{
    public int NotificationId { get; set; } public string Message { get; set; }
    public string Type { get; set; } public string SentDate { get; set; }
    public bool IsRead { get; set; } public int? RelatedDealId { get; set; }
    public int? RelatedBookingId { get; set; }
    public string GroupText => DateTime.TryParse(SentDate, out var dt) &&
        dt.ToLocalTime().Date == DateTime.Today ? "Today" : "Earlier";
    public string DateText => (IsRead ? "Read" : "NEW") + "  |  " + Type + "  |  " +
        (DateTime.TryParse(SentDate, out var dt) ? dt.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt") : SentDate);
    public Color TypeColor => Type switch
    {
        "Payment" => Green, "Deadline" => Yellow, "DealUpdate" => Gold, _ => Gold
    };
    public string IconText => Type switch
    {
        "Payment" => "PKR", "Deadline" => "!", "DealUpdate" => "Deal", _ => "Info"
    };
}
