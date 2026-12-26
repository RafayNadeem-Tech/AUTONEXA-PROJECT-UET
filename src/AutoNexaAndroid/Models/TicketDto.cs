using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class TicketDto : DtoBase
{
    public int TicketId { get; set; } public string UserName { get; set; }
    public string Subject { get; set; } public string Message { get; set; }
    public string Status { get; set; } public string Category { get; set; }
    public List<TicketReplyDto> Replies { get; set; } = new List<TicketReplyDto>();
    public string TitleText => "#" + TicketId + "  " + Subject;
    public string StatusText => Category + "  |  " + Status +
        (string.IsNullOrWhiteSpace(UserName) ? "" : "  |  " + UserName);
    public Color StatusColor => Status == "Closed" ? Green : Status == "Answered" ? Yellow : Gold;
    public string RepliesText => Replies == null || Replies.Count == 0
        ? "No replies yet." : string.Join("\n", Replies.Select(r => r.DetailText));
}
