using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class DealerDocumentDto : DtoBase
{
    public int DocumentId { get; set; } public int ApplicationId { get; set; }
    public int UserId { get; set; } public string FileName { get; set; }
    public string ContentType { get; set; } public int SizeBytes { get; set; }
    public string Status { get; set; } public string UploadedDate { get; set; }
    public string DetailText => "Document #" + DocumentId + "  |  " + FileName +
        "  |  " + (SizeBytes / 1024) + " KB  |  " + Status;
}
