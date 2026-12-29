using System.Security.Cryptography;
using System.Text;

namespace AutoNexaBackend.Services;

// HashPepper: server secret mixed into OTP / CNIC / session hashes (HMAC)
// and used to encrypt refund bank account numbers at rest.
// Production (AUTONEXA_ENVIRONMENT=Production or ASPNETCORE_ENVIRONMENT=
// Production): AUTONEXA_HASH_PEPPER is REQUIRED (32+ characters) from the
// host secret store. The backend refuses to start without it, because a
// pepper file beside the database is defeated by one leaked backup (M10).
// Local PC testing only: a random pepper file in the data folder
// (beside uploads; MySQL itself holds no pepper).
public static class HashPepper
{
    private static byte[] key;

    public static bool IsProduction =>
        string.Equals(Environment.GetEnvironmentVariable("AUTONEXA_ENVIRONMENT"),
            "Production", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
            "Production", StringComparison.OrdinalIgnoreCase);

    public static void Initialize(string dataFolder)
    {
        string env = Environment.GetEnvironmentVariable("AUTONEXA_HASH_PEPPER");
        if (!string.IsNullOrWhiteSpace(env) && env.Length >= 32)
        {
            key = Encoding.UTF8.GetBytes(env);
            return;
        }
        if (IsProduction)
            throw new InvalidOperationException(
                "Production needs AUTONEXA_HASH_PEPPER (32+ random characters) " +
                "from the host secret store. Refusing to start without it.");
        if (!string.IsNullOrWhiteSpace(env) && env.Length >= 16)
        {
            key = Encoding.UTF8.GetBytes(env);
            return;
        }
        string folder = Path.GetFullPath(
            string.IsNullOrWhiteSpace(dataFolder) ? "." : dataFolder);
        string file = Path.Combine(folder, ".autonexa-pepper");
        if (!File.Exists(file))
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(file, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            Console.WriteLine("[Security] Created local hash pepper file in the data folder. " +
                "For production set AUTONEXA_HASH_PEPPER instead and keep it secret.");
        }
        key = Encoding.UTF8.GetBytes(File.ReadAllText(file).Trim());
    }

    public static string Hmac(string purpose, string value)
    {
        if (key == null) Initialize(Directory.GetCurrentDirectory());
        using var hmac = new HMACSHA256(key);
        byte[] hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(purpose + ":" + (value ?? "")));
        return Convert.ToBase64String(hash);
    }

    // ---- Field encryption for refund bank account numbers (AES-256-GCM) ----
    // Stored form: enc:v1:<base64 nonce+ciphertext+tag>. Old plaintext rows
    // are encrypted once at startup (DatabaseHelper migration); reading a
    // plaintext value still works so no refund is ever lost in migration.
    private static byte[] EncryptionKey()
    {
        if (key == null) Initialize(Directory.GetCurrentDirectory());
        return SHA256.HashData(Encoding.UTF8.GetBytes("autonexa-field-encryption:")
            .Concat(key).ToArray());
    }

    public static bool IsEncrypted(string value)
        => value != null && value.StartsWith("enc:v1:", StringComparison.Ordinal);

    public static string EncryptField(string plain)
    {
        if (string.IsNullOrEmpty(plain) || IsEncrypted(plain)) return plain ?? "";
        byte[] nonce = RandomNumberGenerator.GetBytes(12);
        byte[] plainBytes = Encoding.UTF8.GetBytes(plain);
        byte[] cipher = new byte[plainBytes.Length];
        byte[] tag = new byte[16];
        using var aes = new AesGcm(EncryptionKey(), 16);
        aes.Encrypt(nonce, plainBytes, cipher, tag);
        return "enc:v1:" + Convert.ToBase64String(nonce.Concat(cipher).Concat(tag).ToArray());
    }

    public static string DecryptField(string stored)
    {
        if (string.IsNullOrEmpty(stored) || !IsEncrypted(stored)) return stored ?? "";
        try
        {
            byte[] all = Convert.FromBase64String(stored.Substring(7));
            byte[] nonce = all.Take(12).ToArray();
            byte[] tag = all.Skip(all.Length - 16).ToArray();
            byte[] cipher = all.Skip(12).Take(all.Length - 28).ToArray();
            byte[] plain = new byte[cipher.Length];
            using var aes = new AesGcm(EncryptionKey(), 16);
            aes.Decrypt(nonce, cipher, tag, plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch { return ""; } // wrong pepper: never guess, Admin must fix secret
    }
}
