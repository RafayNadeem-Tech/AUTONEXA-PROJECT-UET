using System.Text.Json;
using Microsoft.Maui.Storage;

namespace AutoNexaAndroid.Services;

// CacheService: stale-while-revalidate. Show last good list instantly,
// then refresh silently. Cache lives in the app cache folder, with time.
public static class CacheService
{
    // Versioned cache files: an app update never reads an old shape.
    private const string CacheVersion = "v2";
    private static string PathFor(string key)
        => Path.Combine(FileSystem.CacheDirectory,
            "autonexa-" + CacheVersion + "-" + key + ".json");

    public static void Save<T>(string key, T data)
    {
        try
        {
            var payload = new CachePayload<T> { SavedUtc = DateTime.UtcNow, Data = data };
            File.WriteAllText(PathFor(key), JsonSerializer.Serialize(payload));
        }
        catch { /* cache is best-effort */ }
    }

    public static (bool Found, T Data, DateTime SavedUtc) Load<T>(string key)
    {
        try
        {
            string path = PathFor(key);
            if (!File.Exists(path)) return (false, default(T), DateTime.MinValue);
            var payload = JsonSerializer.Deserialize<CachePayload<T>>(File.ReadAllText(path));
            return payload == null
                ? (false, default(T), DateTime.MinValue)
                : (true, payload.Data, payload.SavedUtc);
        }
        catch { return (false, default(T), DateTime.MinValue); }
    }

    public static bool IsFresh(DateTime savedUtc, int minutes = 5)
        => savedUtc != DateTime.MinValue &&
           (DateTime.UtcNow - savedUtc).TotalMinutes < minutes;

    private class CachePayload<T>
    {
        public DateTime SavedUtc { get; set; }
        public T Data { get; set; }
    }
}
