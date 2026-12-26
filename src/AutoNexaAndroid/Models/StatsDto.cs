using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class StatsDto : DtoBase
{
    public int TotalUsers { get; set; } public int LiveDeals { get; set; }
    public int TotalBookings { get; set; } public decimal TokensHeld { get; set; }
    public decimal TokensPending { get; set; } public int PendingProofs { get; set; }
    public int PendingRefunds { get; set; } public int OpenTickets { get; set; }
    public decimal CommissionEstimate { get; set; } public bool SmtpConfigured { get; set; }
}
