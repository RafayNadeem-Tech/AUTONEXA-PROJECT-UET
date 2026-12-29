using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace AutoNexaAndroid.Services;

// Ui: shared page helpers so every screen behaves the same way:
// semantic status colour, RTL for Urdu, confirm dialog, busy guard.
public static class Ui
{
    public static void SetStatus(Label label, string message, StatusKind kind = StatusKind.Info)
    {
        if (label == null) return;
        label.Text = message ?? "";
        label.IsVisible = !string.IsNullOrWhiteSpace(message);
        // SetAppThemeColor (not a one-time TextColor): a status message
        // already on a cached page must flip with the theme too.
        (string light, string dark) = kind switch
        {
            StatusKind.Success => ("#1E6B2E", "#87E59F"),
            StatusKind.Warning => ("#8A5F0E", "#F2C94C"),
            StatusKind.Error => ("#B3261E", "#F08A80"),
            _ => ("#5C5546", "#CFC8B8")
        };
        label.SetAppThemeColor(Label.TextColorProperty,
            Color.FromArgb(light), Color.FromArgb(dark));
    }

    public static void ApplyLanguage(ContentPage page)
    {
        if (page == null) return;
        page.FlowDirection = LanguageService.IsUrdu
            ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    }

    public static Task<bool> Confirm(ContentPage page, string title, string message,
        string accept = "Yes", string cancel = "Cancel")
        => page.DisplayAlertAsync(title, message, accept, cancel);

    public static Task Alert(ContentPage page, string title, string message, string ok = "OK")
        => page.DisplayAlertAsync(title, message, ok);
}
