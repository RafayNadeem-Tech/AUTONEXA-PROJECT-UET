using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class FavouriteIdsDto : DtoBase
{
    public List<int> CarIds { get; set; } = new List<int>();
    public List<int> DealIds { get; set; } = new List<int>();
}
