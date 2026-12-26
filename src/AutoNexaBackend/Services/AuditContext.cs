namespace AutoNexaBackend.Services;

// AuditContext: who made this HTTP request (hashed IP + short user-agent),
// set by middleware in Program.cs and read by DatabaseHelper.Audit so every
// audit row can answer "from where" without storing a raw IP address.
// AsyncLocal keeps concurrent requests separate. Terminal commands have no
// context and audit rows simply show empty ip/ua.
public static class AuditContext
{
    private static readonly AsyncLocal<(string IpHash, string UserAgent)> Current = new();

    public static void Set(string ipAddress, string userAgent)
    {
        string ipHash = string.IsNullOrWhiteSpace(ipAddress)
            ? "" : HashPepper.Hmac("ip", ipAddress.Trim());
        string ua = (userAgent ?? "").Trim();
        if (ua.Length > 120) ua = ua.Substring(0, 120);
        Current.Value = (ipHash, ua);
    }

    public static (string IpHash, string UserAgent) Get() => Current.Value;
}
