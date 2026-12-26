using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace AutoNexaAndroid.Services;

// Password checklist: green when all rules pass, muted otherwise.
public static class PasswordUi
{
    // Eye button: show/hide password so user can check typing.
    public static void Toggle(Entry entry, Button button)
    {
        if (entry == null) return;
        entry.IsPassword = !entry.IsPassword;
        if (button != null)
        {
            // Real image eye icon (emoji/text glyphs did not show on
            // Rafay's Redmi). Eye = tap to show, eye-off = tap to hide.
            button.Text = "";
            // Theme-bound eye: dark-gold eye on white, pale-gold on black.
            string light = entry.IsPassword ? "icon_eye_dark.png" : "icon_eye_off_dark.png";
            string dark = entry.IsPassword ? "icon_eye.png" : "icon_eye_off.png";
            button.SetBinding(Button.ImageSourceProperty,
                new AppThemeBinding { Light = light, Dark = dark });
            SemanticProperties.SetDescription(button,
                entry.IsPassword ? "Show password" : "Hide password");
        }
        entry.Focus();
        entry.CursorPosition = entry.Text?.Length ?? 0;
    }

    public static double Update(string password, string email, string fullName, Label checklist)
    {
        password ??= "";
        var rules = new (string Text, bool Ok)[]
        {
            ("At least 10 characters", password.Length >= 10),
            ("One uppercase letter (A-Z)", password.Any(char.IsUpper)),
            ("One lowercase letter (a-z)", password.Any(char.IsLower)),
            ("One digit (0-9)", password.Any(char.IsDigit)),
            ("One symbol (for example ! @ # $)", password.Any(c => !char.IsLetterOrDigit(c))),
            ("Does not contain your name or email name",
                PasswordPolicy.Check(password, email, fullName)
                    .All(p => !p.Contains("must not contain")))
        };
        int passed = rules.Count(r => r.Ok);
        checklist.Text = string.Join("\n",
            rules.Select(r => (r.Ok ? "[OK]  " : "[  ]  ") + r.Text));
        if (passed == rules.Length)
            checklist.SetAppThemeColor(Label.TextColorProperty,
                Color.FromArgb("#1E6B2E"), Color.FromArgb("#7BC47F"));
        else
            checklist.SetAppThemeColor(Label.TextColorProperty,
                Color.FromArgb("#5C5546"), Color.FromArgb("#CFC8B8"));
        return (double)passed / rules.Length;
    }
}
