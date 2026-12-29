using System.Threading.Tasks;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;

namespace AutoNexaAndroid.Services;

// Motion: small, cheap animations only (opacity + transform, no layout
// animation), so low-end/mid-range Android phones stay smooth.
// Every animation is skipped when Reduced Motion is on (Appearance page).
public static class Motion
{
    private const string Key = "autonexa_reduced_motion";
    public static bool ReducedMotion
    {
        get => Preferences.Get(Key, false);
        set => Preferences.Set(Key, value);
    }

    // Page entrance: gentle fade + rise. Runs on Appearing.
    public static async void PageIn(ContentPage page)
    {
        if (ReducedMotion || page == null) return;
        page.Opacity = 0;
        page.TranslationY = 14;
        await Task.WhenAll(
            page.FadeToAsync(1, 220, Easing.CubicOut),
            page.TranslateToAsync(0, 0, 220, Easing.CubicOut));
    }

    // Card entrance (first load only; caller guards recycled cells).
    public static async void CardIn(View card)
    {
        if (ReducedMotion || card == null) return;
        card.Opacity = 0;
        card.TranslationY = 16;
        await Task.WhenAll(
            card.FadeToAsync(1, 260, Easing.CubicOut),
            card.TranslateToAsync(0, 0, 260, Easing.CubicOut));
    }

    // Smooth collapsing header: fade out, then hide (no layout thrash).
    public static async void FadeToggle(View view, bool show)
    {
        if (view == null) return;
        if (ReducedMotion)
        {
            view.IsVisible = show;
            view.Opacity = 1;
            return;
        }
        if (show)
        {
            if (view.IsVisible && view.Opacity > 0.9) return;
            view.Opacity = 0;
            view.IsVisible = true;
            await view.FadeToAsync(1, 180, Easing.CubicOut);
        }
        else
        {
            if (!view.IsVisible) return;
            await view.FadeToAsync(0, 150, Easing.CubicIn);
            view.IsVisible = false;
            view.Opacity = 1;
        }
    }

    // Progress bars fill smoothly to their real value.
    public static async void ProgressIn(ProgressBar bar)
    {
        if (bar == null) return;
        double target = bar.Progress;
        if (ReducedMotion || target <= 0) return;
        bar.Progress = 0;
        await bar.ProgressTo(target, 550, Easing.CubicOut);
    }

    // Skeleton shimmer: slow opacity pulse while the skeleton is shown.
    public static async void Shimmer(BoxView box)
    {
        if (ReducedMotion || box == null) return;
        while (box.IsVisible && box.Handler != null)
        {
            await box.FadeToAsync(0.45, 650, Easing.SinInOut);
            if (!box.IsVisible || box.Handler == null) break;
            await box.FadeToAsync(1, 650, Easing.SinInOut);
        }
        box.Opacity = 1;
    }
}
