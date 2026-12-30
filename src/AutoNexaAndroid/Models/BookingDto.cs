using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class BookingDto : DtoBase
{
    public int BookingId { get; set; }
    public int DealId { get; set; }
    public string BuyerName { get; set; }
    public string CarName { get; set; }
    public string BookingDate { get; set; }
    public string Status { get; set; }
    public decimal TokenAmount { get; set; }
    public string TokenStatus { get; set; }
    public string DeliveryStage { get; set; }
    public string[] Stages => new[] { "Booked", "PayOrder", "Allocated", "Ready", "Delivered" };
    public int StageIndex
    {
        get { int i = Array.IndexOf(Stages, DeliveryStage ?? "Booked"); return i < 0 ? 0 : i; }
    }
    public double StageProgress => (StageIndex + 1) / 5.0;
    public string DeliveryText => "Delivery: " + string.Join("  >  ",
        Stages.Select((s, i) => i <= StageIndex ? "[" + s + "]" : s));
    public string TokenText => "Token PKR " + TokenAmount.ToString("N0") + "  |  " + FriendlyToken;
    public string FriendlyToken => TokenStatus switch
    {
        "TokenPending" => "TokenPending - seat reserved, Admin confirms join, no money marked paid",
        "Held" => "Held - verified and refundable",
        "RefundRequested" => "Refund Requested - not paid yet",
        "RefundApproved" => "Refund Approved - payment pending",
        "Refunded" => "Refunded - money returned",
        "Cancelled" => "Cancelled - no verified money was held",
        _ => TokenStatus
    };
    public Color TokenColor => TokenStatus switch
    {
        "Held" or "Refunded" => Green,
        "TokenPending" or "RefundRequested" or "RefundApproved" => Yellow,
        "Cancelled" => Red, _ => Gold
    };
    public string ProofStatus { get; set; }
    // Payment-proof upload is removed for now: Admin confirms the
    // join directly. Token stays pending, no money marked paid.
    public bool CanConfirmJoin => Status == "TokenPending";
    public bool CanCancelJoin => Status != "Cancelled";
    public string NextStepText => Status == "Cancelled" ? "No next step. Booking cancelled."
        : Status == "TokenPending" ? "Next: Admin will confirm your join. No upload needed."
        : Status == "Confirmed" && TokenStatus == "TokenPending"
            ? "Admin confirmed your join. Token is still pending - no money marked paid."
        : TokenStatus == "Held" && Status != "Confirmed" && Status != "PayOrderPending"
            ? "Next: wait for price lock, then record pay order."
        : Status == "PayOrderPending" ? "Pay order recorded. Admin will confirm with you directly."
        : Status == "Confirmed" ? "Next: follow delivery stage below."
        : "Next: check alerts for updates.";
    public string StatusText => "Booking: " + Status + "  |  " +
        (DateTime.TryParse(BookingDate, out var dt) ? dt.ToString("dd MMM yyyy") : BookingDate);
    public string BuyerText => string.IsNullOrWhiteSpace(BuyerName) ? "" : "Buyer: " + BuyerName;
}
