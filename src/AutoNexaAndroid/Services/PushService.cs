namespace AutoNexaAndroid.Services;

// Push notifications abstraction (Android only).
// Real push needs a Firebase project (google-services.json) and Rafay's
// Google account. Until then, in-app notifications + backend reminders
// are the real working system; nothing here fakes push.
public static class PushService
{
    public static bool IsConfigured => false; // true after Firebase setup

    public static string StatusText => IsConfigured
        ? "Push notifications: configured."
        : "Push notifications: not set up yet (Firebase needed). " +
          "In-app alerts and reminders are active.";
}
