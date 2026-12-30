using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Services;

// CNIC typing helper. The numeric keyboard on many phones has no
// dash key, so the app adds dashes itself: type only the 13 digits
// and the field shows 35202-1234567-1. Dashes, dots and spaces typed
// or pasted by the user are ignored. Server checks again.
public static class CnicInput
{
    public static string Digits(string text)
        => new string((text ?? "").Where(char.IsDigit).Take(13).ToArray());

    public static string Format(string text)
    {
        string d = Digits(text);
        if (d.Length <= 5) return d;
        if (d.Length <= 12) return d.Substring(0, 5) + "-" + d.Substring(5);
        return d.Substring(0, 5) + "-" + d.Substring(5, 7) + "-" + d.Substring(12, 1);
    }

    public static bool IsValid(string text)
    {
        string d = Digits(text);
        return d.Length == 13 && d[0] != '0';
    }

    public const string ExampleMessage =
        "CNIC is not correct. Type 13 digits only, for example 35202-1234567-1. " +
        "Dashes come automatically. Do not type dots or letters.";

    // Attach to a CNIC Entry: reformats on every keystroke without
    // fighting the cursor when deleting.
    public static void Attach(Entry entry)
    {
        bool formatting = false;
        entry.TextChanged += (_, e) =>
        {
            if (formatting) return;
            string formatted = Format(e.NewTextValue);
            if (formatted == e.NewTextValue) return;
            formatting = true;
            entry.Text = formatted;
            entry.CursorPosition = formatted.Length;
            formatting = false;
        };
    }
}
