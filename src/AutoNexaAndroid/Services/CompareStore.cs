using Microsoft.Maui.Storage;

namespace AutoNexaAndroid.Services;

// CompareStore: compare picks (max 3 cars) survive page reload/restart.
public static class CompareStore
{
    private const string Key = "autonexa_compare_ids";
    public static List<int> Ids()
    {
        string raw = Preferences.Get(Key, "");
        return raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => int.TryParse(s, out int id) ? id : 0)
            .Where(id => id > 0).Distinct().Take(3).ToList();
    }
    public static bool Contains(int carId) => Ids().Contains(carId);
    public static string Toggle(int carId)
    {
        var ids = Ids();
        if (ids.Contains(carId)) { ids.Remove(carId); Save(ids); return "Removed from compare."; }
        if (ids.Count >= 3) return "Compare is full (3 cars). Remove one first.";
        ids.Add(carId); Save(ids);
        return "Added to compare (" + ids.Count + " of 3).";
    }
    public static void Clear() => Preferences.Remove(Key);
    private static void Save(List<int> ids) => Preferences.Set(Key, string.Join(",", ids));
}
