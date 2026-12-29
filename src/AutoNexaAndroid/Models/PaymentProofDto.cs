using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class PaymentProofDto : DtoBase
{
    public int ProofId { get; set; } public int BookingId { get; set; }
    public string UserName { get; set; } public string FileName { get; set; }
    public string ContentType { get; set; } public string Status { get; set; }
    public int SizeBytes { get; set; } public string Purpose { get; set; }
    public int? PaymentId { get; set; } public decimal ExpectedAmount { get; set; }
    public string DuplicateWarning { get; set; }
    public bool CanReview => Status == "Pending";
    public string DetailText => "Proof #" + ProofId + "  |  Booking #" + BookingId +
        "  |  " + Purpose + "  |  " + FileName + "  |  " + (SizeBytes < 1024 ? SizeBytes + " bytes" : (SizeBytes / 1024.0).ToString("0.#") + " KB");
    public string StatusText => "Status: " + Status +
        (string.IsNullOrWhiteSpace(UserName) ? "" : "  |  " + UserName) +
        (ExpectedAmount > 0 ? "  |  Expected PKR " + ExpectedAmount.ToString("N0") : "") +
        (string.IsNullOrWhiteSpace(DuplicateWarning) ? "" : "  |  WARNING: " + DuplicateWarning);
    public Color StatusColor => Status == "Verified" ? Green : Status == "Rejected" ? Red : Yellow;
}
