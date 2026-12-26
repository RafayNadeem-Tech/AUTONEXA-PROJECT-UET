using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class ReceiptDto : DtoBase
{
    public string ReceiptNumber { get; set; } public string IssuedDate { get; set; }
    public decimal Amount { get; set; } public string IssuedTo { get; set; }
    public string PaymentType { get; set; } public string CarName { get; set; }
    public string BookingStatus { get; set; } public string TokenStatus { get; set; }
    public List<PaymentDto> Payments { get; set; } = new List<PaymentDto>();
    public string AmountText => "PKR " + Amount.ToString("N0");
    public string DateText => DateTime.TryParse(IssuedDate, out var dt)
        ? dt.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt") : IssuedDate;
    public string ShareText => "AutoNexa receipt " + ReceiptNumber + "\n" + CarName +
        "\nVerified amount: PKR " + Amount.ToString("N0") + " (" + PaymentType + ")" +
        "\nIssued to: " + IssuedTo + "\nDate: " + DateText +
        "\nToken status: " + TokenStatus;
}
