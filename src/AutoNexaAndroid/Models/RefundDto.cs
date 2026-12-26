using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class RefundDto : DtoBase
{
    public int RefundId { get; set; } public int BookingId { get; set; }
    public string UserName { get; set; } public string CarName { get; set; }
    public string Reason { get; set; } public string Status { get; set; }
    public decimal TokenAmount { get; set; } public string BankName { get; set; }
    public string AccountTitle { get; set; } public string AccountNumberMasked { get; set; }
    public string DetailText => "Refund #" + RefundId + "  |  " + CarName +
        "  |  PKR " + TokenAmount.ToString("N0");
    public string StatusText => "Status: " + Status + "  (Requested > Approved > Paid)" +
        (string.IsNullOrWhiteSpace(UserName) ? "" : "  |  " + UserName) +
        (string.IsNullOrWhiteSpace(BankName) ? "  |  Bank details missing"
            : "  |  " + BankName + " " + AccountNumberMasked);
    public Color StatusColor => Status == "Paid" ? Green : Status == "Rejected" ? Red : Yellow;
}
