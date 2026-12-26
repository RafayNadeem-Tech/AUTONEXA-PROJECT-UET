using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class PaymentDto : DtoBase
{
    public int PaymentId { get; set; } public int BookingId { get; set; }
    public decimal Amount { get; set; } public string PaymentDate { get; set; }
    public string Status { get; set; } public string PaymentType { get; set; }
    public string ReceiptNumber { get; set; } public string PayOrderNumber { get; set; }
    public string BankName { get; set; }
    public string DetailText => PaymentType + "  |  PKR " + Amount.ToString("N0") + "  |  " + FriendlyStatus +
        (PaymentType == "PayOrder" ? "  |  Pay order " + PayOrderNumber + " (" + BankName + ")"
            : string.IsNullOrWhiteSpace(ReceiptNumber) ? "" : "  |  " + ReceiptNumber);
    public string FriendlyStatus => Status switch
    {
        "PendingVerification" => "Pending verification - not marked paid",
        "Completed" => "Completed - verified", "Rejected" => "Rejected",
        "Refunded" => "Refunded", _ => Status
    };
    public Color StatusColor => Status == "Completed" ? Green :
        Status == "PendingVerification" ? Yellow : Red;
}
