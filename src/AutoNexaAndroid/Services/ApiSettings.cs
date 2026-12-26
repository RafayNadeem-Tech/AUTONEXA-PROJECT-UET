using Microsoft.Maui.Storage;

namespace AutoNexaAndroid.Services;

// ONE place for the backend address.
//
// DEBUG (local demo, two ways to reach Rafay's laptop backend):
//   1. USB cable: host "localhost" + adb reverse tcp:5080 tcp:5080.
//   2. Wi-Fi, no wire: phone and laptop on the SAME Wi-Fi, type the
//      laptop LAN IP (ipconfig IPv4, e.g. 192.168.1.10) in the Login
//      screen "Server (Wi-Fi demo)" box and tap Save + Test. The IP is
//      saved on the phone (Preferences) and can be changed any time
//      the router gives the laptop a new IP. Only private LAN IPs,
//      localhost and the emulator address are accepted.
//   The phone talks HTTP to the laptop backend on port 5080 only.
//   MySQL stays on the laptop (localhost:3306, backend only): the
//   phone never connects to MySQL and 3306 is never opened on Wi-Fi.
//
// RELEASE: fixed HTTPS domain only. The saved LAN IP is ignored, no
// arbitrary public http address can be entered, and cleartext is off
// (network_security_config). Replace the placeholder with the real
// HTTPS domain before publishing - never ship localhost or a home IP.
public static class ApiSettings
{
    private const string HostKey = "autonexa_server_host";
    public const string DefaultHost = "localhost";
    public const int BackendPort = 5080;

#if DEBUG
    public static string ServerHost
    {
        get
        {
            string saved = Preferences.Get(HostKey, DefaultHost);
            return IsAllowedLocalHost(saved) ? NormalizeHost(saved) : DefaultHost;
        }
    }

    public static string BaseUrl => "http://" + ServerHost + ":" + BackendPort;

    // Save a Wi-Fi demo host. Returns null on success, else the error
    // to show. Accepts "192.168.1.10", "192.168.1.10:5080" or a pasted
    // "http://192.168.1.10:5080" and keeps only the host part.
    public static string SaveServerHost(string input)
    {
        string host = NormalizeHost(input);
        if (!IsAllowedLocalHost(host))
            return "Enter the laptop Wi-Fi IP only, for example 192.168.1.10 " +
                   "(same Wi-Fi, private IP). Public addresses are not allowed.";
        Preferences.Set(HostKey, host);
        return null;
    }

    public static void ResetServerHost() => Preferences.Remove(HostKey);

    private static string NormalizeHost(string input)
    {
        string host = (input ?? "").Trim();
        if (host.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            host = host.Substring(7);
        else if (host.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            host = host.Substring(8);
        int slash = host.IndexOf('/');
        if (slash >= 0) host = host.Substring(0, slash);
        int colon = host.LastIndexOf(':');
        if (colon > 0) host = host.Substring(0, colon);
        return host.Trim().TrimEnd('.').ToLowerInvariant();
    }

    // Private LAN only: localhost, emulator host, 127.0.0.1 and
    // RFC1918 ranges 10/8, 172.16/12, 192.168/16. No public IP, no
    // public hostname, so a Debug build can never be pointed at an
    // arbitrary internet http server from this setting.
    public static bool IsAllowedLocalHost(string host)
    {
        host = NormalizeHost(host);
        if (host == "localhost" || host == "10.0.2.2" || host == "127.0.0.1")
            return true;
        string[] parts = host.Split('.');
        if (parts.Length != 4) return false;
        int[] n = new int[4];
        for (int i = 0; i < 4; i++)
            if (!int.TryParse(parts[i], out n[i]) || n[i] < 0 || n[i] > 255 ||
                parts[i] != n[i].ToString())
                return false;
        return n[0] == 10
            || (n[0] == 172 && n[1] >= 16 && n[1] <= 31)
            || (n[0] == 192 && n[1] == 168);
    }
#else
    public static string ServerHost => "your-autonexa-domain.example";
    public const string BaseUrl = "https://your-autonexa-domain.example";
    public static string SaveServerHost(string input) =>
        "Server setting is only for local Debug demo builds.";
    public static void ResetServerHost() { }
    public static bool IsAllowedLocalHost(string host) => false;
#endif
}
