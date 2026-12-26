using AutoNexaAndroid.Models;
using Microsoft.Maui.Storage;

namespace AutoNexaAndroid.Services;

// SessionStore: saves only the session token + basic user info on the
// phone so the user stays logged in. Password is never saved.
public static class SessionStore
{
    public static async Task Save(string token, UserDto user)
    {
        ApiClient.Token = token;
        ApiClient.CurrentUser = user;
        // Token only in SecureStorage (encrypted). Never plain Preferences:
        // if secure storage fails, user simply logs in again next time.
        try { await SecureStorage.SetAsync("autonexa_token", token); }
        catch { }
        // No user JSON in plain Preferences (email/phone/masked CNIC are
        // personal data, M9). Restore() fetches the user from /api/auth/me.
        Preferences.Remove("autonexa_user");
    }

    public static async Task<bool> Restore()
    {
        string token = null;
        try { token = await SecureStorage.GetAsync("autonexa_token"); }
        catch { }
        if (string.IsNullOrWhiteSpace(token)) return false;
        ApiClient.Token = token;
        var (ok, _, user) = await ApiClient.Get<UserDto>("api/auth/me");
        if (!ok) { await Clear(); return false; }
        ApiClient.CurrentUser = user;
        return true;
    }

    public static async Task Clear()
    {
        ApiClient.Token = null;
        ApiClient.CurrentUser = null;
        try { SecureStorage.Remove("autonexa_token"); } catch { }
        Preferences.Remove("autonexa_token");
        Preferences.Remove("autonexa_user");
        await Task.CompletedTask;
    }
}
