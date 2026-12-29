using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using AutoNexaAndroid.Services;

namespace AutoNexaAndroid.Models;

// Small base: lets heart/badge state update on screen without reload.
public abstract class DtoBase : INotifyPropertyChanged
{
    protected DtoBase()
    {
        // Bound semantic colours (StatusColor/SavingColor/...) are read
        // once per cell. Cached Shell-tab pages keep old cells, so on
        // theme switch re-notify everything or pale dark-mode colours
        // stay on white (and dark light-mode colours stay on black).
        ThemeService.RegisterWeak(this, () => Notify(null));
    }
    public event PropertyChangedEventHandler PropertyChanged;
    protected void Notify(string name)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    protected static bool Dark => Application.Current != null &&
        Application.Current.UserAppTheme == AppTheme.Dark;
    public static Color Green => Color.FromArgb(Dark ? "#8EE1AF" : "#11633F");
    public static Color Yellow => Color.FromArgb(Dark ? "#F2C94C" : "#8A5F0E");
    public static Color Red => Color.FromArgb(Dark ? "#F08A80" : "#B3261E");
    public static Color Gold => Color.FromArgb(Dark ? "#EFC775" : "#83560D");
    public static string Absolute(string relative)
        => string.IsNullOrWhiteSpace(relative) ? "car_placeholder.png"
            : ApiSettings.BaseUrl.TrimEnd('/') + "/" + relative.TrimStart('/');
}
