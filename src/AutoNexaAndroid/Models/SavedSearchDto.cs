using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

public class SavedSearchDto : DtoBase
{
    public int SearchId { get; set; } public string Name { get; set; }
    public string QueryText { get; set; } public string FiltersJson { get; set; }
    public string CreatedDate { get; set; }
    public string DetailText => Name + (string.IsNullOrWhiteSpace(QueryText) ? "" : "  |  " + QueryText);
}
