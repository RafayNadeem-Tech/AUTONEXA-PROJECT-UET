using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

// Admin queue: buyer cancellation requests after price lock/pay order.
// Buyer cannot cancel directly then; Admin approves or rejects here.
public class CancellationDto : DtoBase
{
    public int RequestId { get; set; } public int BookingId { get; set; }
    public string UserName { get; set; } public string CarName { get; set; }
    public string Reason { get; set; } public string Status { get; set; }
    public string CreatedDate { get; set; } public string ReviewNote { get; set; }
    public string DetailText => "Request #" + RequestId + "  |  Booking #" + BookingId +
        "  |  " + CarName;
    public string StatusText => "Status: " + Status +
        (string.IsNullOrWhiteSpace(UserName) ? "" : "  |  " + UserName) +
        (string.IsNullOrWhiteSpace(Reason) ? "" : "  |  " + Reason);
    public Color StatusColor => Status == "Approved" ? Green :
        Status == "Rejected" ? Red : Yellow;
}
