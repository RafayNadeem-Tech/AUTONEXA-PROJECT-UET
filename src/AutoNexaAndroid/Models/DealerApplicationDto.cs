using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class DealerApplicationDto : DtoBase
{
    public int ApplicationId { get; set; } public int UserId { get; set; }
    public string UserName { get; set; } public string Email { get; set; }
    public string ShopName { get; set; } public string Address { get; set; }
    public string City { get; set; } public string Phone { get; set; }
    public string DocumentNote { get; set; } public string Status { get; set; }
    public string ReviewNote { get; set; } public int DocumentCount { get; set; }
    public string DetailText => UserName + " (" + Email + ")  |  " + City + "  |  " + Phone +
        "  |  Documents: " + DocumentCount;
    public string StatusText => "Status: " + Status +
        (string.IsNullOrWhiteSpace(DocumentNote) ? "" : "  |  Doc note: " + DocumentNote) +
        (string.IsNullOrWhiteSpace(ReviewNote) ? "" : "  |  Note: " + ReviewNote);
    public Color StatusColor => Status == "Approved" ? Green : Status == "Rejected" ? Red : Yellow;
}
