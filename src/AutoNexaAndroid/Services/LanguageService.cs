using Microsoft.Maui.Storage;

namespace AutoNexaAndroid.Services;

// LanguageService: English / Urdu for main screens (tabs, headings,
// buttons, forms). Server messages stay English for now - Profile says
// this honestly. Urdu pages use RTL FlowDirection (Ui.ApplyLanguage).
// Switching recreates the shell/login so it applies instantly.
public static class LanguageService
{
    public const string English = "English";
    public const string Urdu = "Urdu";
    public static string Current => Preferences.Get("autonexa_language", English);
    public static bool IsUrdu => Current == Urdu;
    public static void Set(string language)
        => Preferences.Set("autonexa_language", language == Urdu ? Urdu : English);

    private static readonly Dictionary<string, (string En, string Ur)> Strings =
        new Dictionary<string, (string, string)>
    {
        ["Deals"] = ("Deals", "ڈیلز"), ["Cars"] = ("Single Cars", "گاڑیاں"),
        ["Bookings"] = ("Bookings", "بکنگز"), ["Alerts"] = ("Alerts", "اطلاعات"),
        ["Profile"] = ("Profile", "پروفائل"), ["Admin"] = ("Admin", "ایڈمن"),
        ["Dealer"] = ("Dealer", "ڈیلر"), ["Login"] = ("Login", "لاگ ان"),
        ["SignUp"] = ("Sign Up", "اکاؤنٹ بنائیں"),
        ["Welcome"] = ("Sign in to access group car deals in Pakistan.",
                       "گروپ کار خریداری - مل کر خریدیں، کم ادا کریں۔"),
        ["Logout"] = ("Logout", "لاگ آؤٹ"), ["Support"] = ("Support", "مدد"),
        ["Wishlist"] = ("Wishlist", "پسندیدہ"),
        ["GroupDeals"] = ("Group deals", "گروپ ڈیلز"),
        ["Catalogue"] = ("Cars", "گاڑیاں"),
        ["SearchCars"] = ("Search make or model", "کمپنی یا ماڈل تلاش کریں"),
        ["SearchDeals"] = ("Search group deals", "گروپ ڈیل تلاش کریں"),
        ["JoinGroup"] = ("Join Group", "گروپ میں شامل ہوں"),
        ["SeeDeals"] = ("See Group Deals", "گروپ ڈیلز دیکھیں"),
        ["Retry"] = ("Retry", "دوبارہ کوشش کریں"),
        ["Email"] = ("Email", "ای میل"), ["Password"] = ("Password", "پاس ورڈ"),
        ["ForgotPassword"] = ("Forgot password?", "پاس ورڈ بھول گئے؟"),
        ["FullName"] = ("Full name", "پورا نام"),
        ["Phone"] = ("Phone number", "فون نمبر"),
        ["ConfirmPassword"] = ("Confirm password", "پاس ورڈ دوبارہ لکھیں"),
        ["CreateAccount"] = ("Create Account", "اکاؤنٹ بنائیں"),
        ["VerifyOtp"] = ("Verify OTP", "او ٹی پی تصدیق کریں"),
        ["ResendOtp"] = ("Resend OTP", "او ٹی پی دوبارہ بھیجیں"),
        ["MyBookings"] = ("My Bookings", "میری بکنگز"),
        ["Notifications"] = ("Notifications", "اطلاعات"),
        ["Compare"] = ("Compare", "موازنہ"),
        ["Calculator"] = ("EMI Calculator", "قسط کیلکولیٹر"),
        ["Save"] = ("Save", "محفوظ کریں"), ["Cancel"] = ("Cancel", "منسوخ کریں"),
        ["Submit"] = ("Submit", "جمع کریں"), ["Upload"] = ("Upload", "اپ لوڈ کریں"),
        ["Receipt"] = ("Receipt", "رسید"), ["Agreement"] = ("Agreement", "معاہدہ"),
        ["PayOrder"] = ("Pay Order", "پے آرڈر"),
        ["UploadProof"] = ("Upload Proof", "ثبوت اپ لوڈ کریں"),
        ["NoCars"] = ("No cars found. Try different filters.",
                      "کوئی گاڑی نہیں ملی۔ فلٹر بدل کر دیکھیں۔"),
        ["NoDeals"] = ("No group deals yet. Check again soon.",
                       "ابھی کوئی گروپ ڈیل نہیں۔ جلد دوبارہ دیکھیں۔"),
        ["NoBookings"] = ("No bookings yet. Join a group deal to start.",
                          "ابھی کوئی بکنگ نہیں۔ گروپ ڈیل میں شامل ہوں۔"),
        ["NoAlerts"] = ("No alerts yet.", "ابھی کوئی اطلاع نہیں۔"),
        ["Loading"] = ("Loading...", "لوڈ ہو رہا ہے..."),
        ["Appearance"] = ("Appearance & Language", "ظاہری شکل اور زبان"),
        ["Identity"] = ("Identity (CNIC)", "شناخت (شناختی کارڈ)"),
        ["Security"] = ("Security", "حفاظت"),
        ["Terms"] = ("Terms & Privacy", "شرائط اور پرائیویسی"),
        ["FavouriteCars"] = ("Favourite Cars", "پسندیدہ گاڑیاں"),
        ["SavedSearch"] = ("Saved Search", "محفوظ تلاش"),
        ["Filters"] = ("Filters", "فلٹرز"), ["Sort"] = ("Sort", "ترتیب"),
        ["Clear"] = ("Clear", "صاف کریں"),
        ["TokenPending"] = ("Seat reserved - token pending verification",
                            "سیٹ محفوظ ہے - ٹوکن تصدیق باقی ہے"),
        ["Refundable"] = ("Refundable token", "قابلِ واپسی ٹوکن"),
    };

    public static string T(string key)
    {
        if (!Strings.TryGetValue(key, out var pair)) return key;
        return IsUrdu ? pair.Ur : pair.En;
    }
}
