using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class DealerBookingDto : DtoBase
{
    public int BookingId { get; set; } public string BuyerFirstName { get; set; }
    public string CarName { get; set; } public string Status { get; set; }
    public string TokenStatus { get; set; } public string DeliveryStage { get; set; }
    public string DetailText => BuyerFirstName + "  |  " + CarName + "  |  " + Status +
        "  |  Token: " + TokenStatus + "  |  " + DeliveryStage;
}
