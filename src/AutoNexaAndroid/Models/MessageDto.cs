using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class MessageDto : DtoBase
{
    public string Message { get; set; } public string Error { get; set; }
    public string Token { get; set; } public UserDto User { get; set; }
    public int BookingId { get; set; } public int QuoteId { get; set; }
    public int CarId { get; set; } public int DealId { get; set; }
    public bool OtpRequired { get; set; } public int ApplicationId { get; set; }
    // OTP attempt id: created only after password check for Login/Delete,
    // so the OTP alone can never create a session (security fix H1).
    public string AttemptId { get; set; } public int RefundId { get; set; }
    public int ProofId { get; set; } public int TicketId { get; set; }
    public int DocumentId { get; set; } public int SearchId { get; set; }
    public int Added { get; set; } public int Unread { get; set; }
}
