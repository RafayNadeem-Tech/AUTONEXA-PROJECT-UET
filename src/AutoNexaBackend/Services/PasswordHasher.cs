using System.Security.Cryptography;
using System.Text;

namespace AutoNexaBackend.Services;

// Passwords and OTP codes are NEVER saved as plain text.
// We save a PBKDF2 hash (+ salt for passwords). Even if someone opens
// the database file on the server, they cannot read the real password.
public static class PasswordHasher
{
    public static (string Hash, string Salt) HashPassword(string password)
    {
        byte[] saltBytes = RandomNumberGenerator.GetBytes(16);
        byte[] hashBytes = Rfc2898DeriveBytes.Pbkdf2(
            password, saltBytes, 100_000, HashAlgorithmName.SHA256, 32);
        return (Convert.ToBase64String(hashBytes), Convert.ToBase64String(saltBytes));
    }

    public static bool CheckPassword(string password, string savedHash, string savedSalt)
    {
        // Reject oversized input before hashing (CPU cost, M11). Real
        // passwords are capped at 128 characters by PasswordPolicy.
        if (password == null || password.Length > 128) return false;
        try {
        byte[] saltBytes = Convert.FromBase64String(savedSalt ?? "");
        byte[] hashBytes = Rfc2898DeriveBytes.Pbkdf2(
            password, saltBytes, 100_000, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(
            hashBytes, Convert.FromBase64String(savedHash ?? ""));
        } catch { return false; }
    }

    // Same PBKDF2 cost as a real check, for unknown emails, so login
    // timing does not reveal whether an account exists (M3).
    public static void DummyCheck(string password)
    {
        if (password == null || password.Length > 128) password = "dummy-password";
        Rfc2898DeriveBytes.Pbkdf2(password, new byte[16], 100_000,
            HashAlgorithmName.SHA256, 32);
    }

    // Salted by server pepper (HMAC): a leaked database alone cannot
    // brute-force the 6-digit OTP. See HashPepper.cs.
    public static string HashOtp(string otp) => HashPepper.Hmac("otp", otp);

    // Session token: phone holds the plain token, database holds only
    // its hash, so a stolen database cannot be used to log in.
    public static string NewSessionToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace("+", "-").Replace("/", "_").TrimEnd('=');

    public static string HashToken(string token) => HashPepper.Hmac("session", token);
}

