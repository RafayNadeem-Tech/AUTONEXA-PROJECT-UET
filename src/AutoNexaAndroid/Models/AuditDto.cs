using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class AuditDto : DtoBase
{
    public int AuditId { get; set; } public string ActorName { get; set; }
    public string Action { get; set; } public string Details { get; set; }
    public string CreatedDate { get; set; }
    public string DetailText => Action + "  |  " + Details;
    public string DateText => ActorName + "  |  " +
        (DateTime.TryParse(CreatedDate, out var dt)
            ? dt.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt") : CreatedDate);
}
