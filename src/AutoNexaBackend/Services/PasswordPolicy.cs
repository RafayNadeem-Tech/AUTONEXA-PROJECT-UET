namespace AutoNexaBackend.Services;

// Strong password policy - SAME rules in backend and Android app
// (Android copy: Services/PasswordPolicy.cs). Server always re-checks,
// so a modified app cannot bypass it.
public static class PasswordPolicy
{
    public const int MinLength = 10;

    // Returns list of failed rules. Empty list = strong password.
    public static List<string> Check(string password, string email, string fullName)
    {
        var problems = new List<string>();
        password ??= "";
        if (password.Length > 128) problems.Add("maximum 128 characters");
        if (password.Length < MinLength) problems.Add("at least 10 characters");
        if (!password.Any(char.IsUpper)) problems.Add("one uppercase letter (A-Z)");
        if (!password.Any(char.IsLower)) problems.Add("one lowercase letter (a-z)");
        if (!password.Any(char.IsDigit)) problems.Add("one digit (0-9)");
        if (!password.Any(c => !char.IsLetterOrDigit(c))) problems.Add("one symbol (for example ! @ # $)");
        string local = (email ?? "").Split('@')[0];
        if (local.Length >= 3 && password.Contains(local, StringComparison.OrdinalIgnoreCase))
            problems.Add("must not contain your email name");
        string first = (fullName ?? "").Trim().Split(' ')[0];
        if (first.Length >= 3 && password.Contains(first, StringComparison.OrdinalIgnoreCase))
            problems.Add("must not contain your name");
        return problems;
    }

    public static bool IsStrong(string password, string email, string fullName)
        => Check(password, email, fullName).Count == 0;

    public static string Describe(string password, string email, string fullName)
    {
        var problems = Check(password, email, fullName);
        return problems.Count == 0 ? "" :
            "Password is weak. It needs: " + string.Join(", ", problems) + ".";
    }
}
