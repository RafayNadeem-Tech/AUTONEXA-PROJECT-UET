using System.Security.Cryptography;
using System.Text;

namespace AutoNexaBackend.Services;

// ImageUrlSigner: short-lived signed URLs for pictures of pending/rejected
// dealer cars. The phone Image control cannot send a login header, so the
// dealer/admin list response carries ?exp=&sig= for their own hidden cars.
// Public approved cars need no signature. A guessed sequential image id
// without a valid signature gets 404 (penetration test M1).
public static class ImageUrlSigner
{
    private static string Sign(int imageId, long expiryUnix)
    {
        string mac = HashPepper.Hmac("carimg", imageId + ":" + expiryUnix);
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(mac))
            .Replace("+", "-").Replace("/", "_").TrimEnd('=').Substring(0, 32);
    }

    public static string SignedQuery(int imageId)
    {
        long expiry = DateTimeOffset.UtcNow.AddDays(7).ToUnixTimeSeconds();
        return "?exp=" + expiry + "&sig=" + Sign(imageId, expiry);
    }

    public static bool IsValid(int imageId, string exp, string sig)
    {
        if (!long.TryParse(exp, out long expiry)) return false;
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (expiry < now || expiry > now + 8 * 24 * 3600) return false;
        string expected = Sign(imageId, expiry);
        return sig != null && sig.Length == expected.Length &&
            CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(sig), Encoding.UTF8.GetBytes(expected));
    }
}
