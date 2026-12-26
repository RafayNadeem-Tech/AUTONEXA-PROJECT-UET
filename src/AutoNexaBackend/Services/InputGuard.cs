namespace AutoNexaBackend.Services;

// InputGuard: one place for field-length caps and plain-text cleaning.
// Every user-typed field has a maximum length, so a modified app cannot
// store megabyte text in tickets, searches, notes or bank fields.
// Clean() also removes angle brackets and control characters from free
// text (defence in depth: the MAUI app shows labels, never HTML, but a
// future web page must not inherit stored script text).
public static class InputGuard
{
    public static bool TooLong(string value, int max)
        => value != null && value.Length > max;

    public static string Clean(string value, int max)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var chars = value.Where(c => c == '\n' || c == '\t' ||
            (!char.IsControl(c) && c != '<' && c != '>')).ToArray();
        string text = new string(chars).Trim();
        return text.Length <= max ? text : text.Substring(0, max);
    }

    // Returns an error message when any (value, max, label) is too long.
    public static string Check(params (string Value, int Max, string Label)[] fields)
    {
        foreach (var (value, max, label) in fields)
            if (TooLong(value, max))
                return label + " is too long (maximum " + max + " characters).";
        return null;
    }
}
