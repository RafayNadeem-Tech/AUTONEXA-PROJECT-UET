using System.Security.Cryptography;
using System.Text;

namespace AutoNexaBackend.Services;

// CNIC helper: format check (13 digits), masked display, hash storage.
// Full CNIC is never stored or shown to Admin.
public static class CnicHelper
{
    public static string Digits(string cnic)
        => new string((cnic ?? "").Where(char.IsDigit).ToArray());

    public static bool IsValid(string cnic)
    {
        string d = Digits(cnic);
        return d.Length == 13 && d[0] != '0';
    }

    public static string Mask(string cnic)
    {
        string d = Digits(cnic);
        return d.Length == 13 ? d.Substring(0, 5) + "-*******-" + d.Substring(12, 1) : "***";
    }

    public static string Format(string cnic)
    {
        string d = Digits(cnic);
        return d.Length == 13 ? d.Substring(0, 5) + "-" + d.Substring(5, 7) + "-" + d.Substring(12, 1) : cnic;
    }

    // HMAC with server pepper, not plain SHA-256 (CNIC has known structure).
    public static string Hash(string cnic) => HashPepper.Hmac("cnic", Digits(cnic));
}
