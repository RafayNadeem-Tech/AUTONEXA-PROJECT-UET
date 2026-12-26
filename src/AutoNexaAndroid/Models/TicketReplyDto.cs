using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class TicketReplyDto : DtoBase
{
    public int ReplyId { get; set; } public string UserName { get; set; }
    public string Role { get; set; } public string Message { get; set; }
    public string DetailText => Role + " " + UserName + ": " + Message;
}
