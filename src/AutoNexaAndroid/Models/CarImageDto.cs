using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class CarImageDto : DtoBase
{
    public int ImageId { get; set; } public int VehicleId { get; set; }
    public bool IsMain { get; set; } public int SortOrder { get; set; }
    public string ImageUrl { get; set; } public string FullImageUrl { get; set; }
    // Gallery/detail shows the full picture; lists use the thumbnail.
    public string PictureUrl => Absolute(
        string.IsNullOrWhiteSpace(FullImageUrl) ? ImageUrl : FullImageUrl);
    public string ThumbUrl => Absolute(ImageUrl);
    public string CounterText => IsMain ? "Main picture" : "Picture";
}
