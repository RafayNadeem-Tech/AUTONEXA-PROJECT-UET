using System.Net;
using System.Threading.RateLimiting;
using AutoNexaBackend.Controllers;
using AutoNexaBackend.Data;
using AutoNexaBackend.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

// AutoNexa Backend API v4 - Group Car Buying System.
// Stack: C#/.NET (ASP.NET Core) + MySQL 8.0. The phone talks only to
// this backend (USB localhost or Wi-Fi LAN IP, port 5080); only this
// backend talks to MySQL on localhost:3306. Never expose 3306.
// Run server:      dotnet run --project src/AutoNexaBackend
// Create Admin:    terminal ONLY, see README (no app screen, no endpoint):
//   $env:AUTONEXA_ADMIN_NAME="..."; $env:AUTONEXA_ADMIN_EMAIL="..."
//   $env:AUTONEXA_ADMIN_PHONE="+92..."; $env:AUTONEXA_ADMIN_PASSWORD="..."
//   dotnet run --project src/AutoNexaBackend -- create-admin
// Reset Admin pw:  dotnet run --project src/AutoNexaBackend -- reset-admin-password
// Test buyer:      dotnet run --project src/AutoNexaBackend -- create-test-buyer
//   (email/password from AUTONEXA_TEST_BUYER_* env vars, chosen at setup
//   time on the laptop; normally run by 5-SETUP-TEST-DATA.ps1)
// Secrets ONLY in environment variables, never in code or zip.

// Terminal commands must NEVER fall through to the web host. An
// unknown/misspelled command (or an old build without the command)
// previously started the backend with SMTP unset, so login failed.
// Any argument that is not a known terminal command exits here.
string command = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : "";
string[] terminalCommands = { "check-smtp", "create-admin",
    "create-test-buyer", "create-sample-account",
    "reset-admin-password", "unlock-account", "convert-to-dealer",
    "run-reminders" };
if (command.Length > 0 && !terminalCommands.Contains(command))
{
    Console.Error.WriteLine("Unknown AutoNexa terminal command: " + args[0]);
    Console.Error.WriteLine("Known commands: " + string.Join(", ", terminalCommands));
    Console.Error.WriteLine("Backend was NOT started. Run with no command to start the backend.");
    return 2;
}
if (command == "convert-to-dealer")
{
    // Validate before touching the database: placeholder text from
    // instructions must fail clearly, never convert/start anything.
    string convertEmail = (Environment.GetEnvironmentVariable(
        "AUTONEXA_CONVERT_EMAIL") ?? "").Trim().ToLowerInvariant();
    bool placeholder = convertEmail.Length == 0
        || convertEmail.Contains("your-")
        || convertEmail.Contains("example")
        || convertEmail.Contains("placeholder");
    bool shapeOk = System.Text.RegularExpressions.Regex.IsMatch(
        convertEmail, @"^[^@\s]+@[^@\s]+\.[^@\s]+$");
    if (placeholder || !shapeOk)
    {
        Console.Error.WriteLine(
            "Set AUTONEXA_CONVERT_EMAIL to the real Buyer email first, " +
            "for example in 6-CONVERT-TO-DEALER.ps1. Nothing was changed; backend was NOT started.");
        return 2;
    }
    Environment.SetEnvironmentVariable("AUTONEXA_CONVERT_EMAIL", convertEmail);
}

if (command == "check-smtp")
{
    var mail = new EmailService();
    if (!mail.IsConfigured)
    {
        Console.Error.WriteLine("Configure the SMTP host, username and app password first.");
        return 1;
    }
    try
    {
        int workingPort = mail.CheckConnection();
        // Machine-readable line for 1-START-BACKEND.ps1: it sets
        // AUTONEXA_SMTP_PORT to the port that actually worked
        // (465 direct TLS, or 587 STARTTLS fallback) for the run.
        Console.WriteLine("AUTONEXA_SMTP_WORKING_PORT=" + workingPort);
        return 0;
    }
    catch (Exception) { return 1; }
}

// MySQL connection secret: ONLY from this environment variable.
// Example (typed on the laptop, never in code/zip/chat):
//   Server=127.0.0.1;Port=3306;Database=autonexa;User ID=autonexa_app;Password=...
string mysqlConnection =
    Environment.GetEnvironmentVariable("AUTONEXA_MYSQL_CONNECTION") ?? "";
// Local pepper file lives beside uploads (production uses the
// AUTONEXA_HASH_PEPPER secret instead; see HashPepper.cs).
string uploadDir = Environment.GetEnvironmentVariable("AUTONEXA_UPLOAD_DIR")
    ?? Path.Combine(Directory.GetCurrentDirectory(), "uploads");
string dataFolder = Environment.GetEnvironmentVariable("AUTONEXA_DATA_DIR")
    ?? Path.GetDirectoryName(Path.GetFullPath(uploadDir))
    ?? Directory.GetCurrentDirectory();
Directory.CreateDirectory(dataFolder);
HashPepper.Initialize(dataFolder);
var db = new DatabaseHelper(mysqlConnection);
var emailService = new EmailService();
var auth = new AuthService(db, emailService);
var deals = new DealService(db);

// ---- Terminal-only Admin commands (exit before starting the server) ----
if (command == "create-admin")
{
    var (ok, message) = auth.CreateAdminFromTerminal(
        Environment.GetEnvironmentVariable("AUTONEXA_ADMIN_NAME") ?? "",
        Environment.GetEnvironmentVariable("AUTONEXA_ADMIN_EMAIL") ?? "",
        Environment.GetEnvironmentVariable("AUTONEXA_ADMIN_PHONE") ?? "",
        Environment.GetEnvironmentVariable("AUTONEXA_ADMIN_PASSWORD") ?? "");
    Console.WriteLine(message);
    return ok ? 0 : 1;
}
if (command == "create-test-buyer")
{
    var (ok, message) = auth.CreateTestBuyerFromTerminal(
        Environment.GetEnvironmentVariable("AUTONEXA_TEST_BUYER_EMAIL") ?? "",
        Environment.GetEnvironmentVariable("AUTONEXA_TEST_BUYER_PASSWORD") ?? "",
        Environment.GetEnvironmentVariable("AUTONEXA_TEST_BUYER_RESET_PASSWORD") == "true");
    Console.WriteLine(message);
    return ok ? 0 : 1;
}
if (command == "create-sample-account")
{
    var (ok, message) = auth.CreateSampleAccountFromTerminal(
        Environment.GetEnvironmentVariable("AUTONEXA_SAMPLE_EMAIL") ?? "",
        Environment.GetEnvironmentVariable("AUTONEXA_SAMPLE_PASSWORD") ?? "",
        Environment.GetEnvironmentVariable("AUTONEXA_SAMPLE_NAME") ?? "",
        Environment.GetEnvironmentVariable("AUTONEXA_SAMPLE_ROLE") ?? "Buyer",
        Environment.GetEnvironmentVariable("AUTONEXA_SAMPLE_IDENTITY") ?? "NotSubmitted",
        Environment.GetEnvironmentVariable("AUTONEXA_SAMPLE_ACTIVE") != "false",
        Environment.GetEnvironmentVariable("AUTONEXA_SAMPLE_EMAIL_VERIFIED") != "false");
    Console.WriteLine(message);
    return ok ? 0 : 1;
}
if (command == "reset-admin-password")
{
    var (ok, message) = auth.ResetAdminPasswordFromTerminal(
        Environment.GetEnvironmentVariable("AUTONEXA_ADMIN_EMAIL") ?? "",
        Environment.GetEnvironmentVariable("AUTONEXA_ADMIN_NEW_PASSWORD") ?? "");
    Console.WriteLine(message);
    return ok ? 0 : 1;
}
if (command == "unlock-account")
{
    // Terminal-only lockout rescue (M4): AUTONEXA_ADMIN_EMAIL=<email>
    bool unlocked = db.UnlockAccountByEmail(
        Environment.GetEnvironmentVariable("AUTONEXA_ADMIN_EMAIL") ?? "");
    Console.WriteLine(unlocked
        ? "Account unlocked. Login lockout cleared."
        : "No account found with that email.");
    return unlocked ? 0 : 1;
}
if (command == "convert-to-dealer")
{
    // Terminal-only: convert existing Buyer account to Dealer by email.
    // No password needed/changed; bookings/wishlist/history preserved.
    string email = Environment.GetEnvironmentVariable("AUTONEXA_CONVERT_EMAIL") ?? "";
    var target = db.GetUserByEmail(email);
    if (target == null) { Console.WriteLine("No account found with that email."); return 1; }
    if (target.Role == "Admin") { Console.WriteLine("Admin account cannot be converted."); return 1; }
    if (target.Role == "Dealer") { Console.WriteLine("Account is already Dealer: " + target.Email); return 0; }
    db.SetUserRole(target.UserId, "Dealer");
    db.Audit(target.UserId, "RoleChangedTerminal", "Buyer -> Dealer by terminal convert-to-dealer");
    Console.WriteLine("Converted to Dealer: " + target.Email + ". Login again with same password + OTP. Buyer features remain available.");
    return 0;
}
if (command == "run-reminders")
{
    int sent = db.RunReminders();
    Console.WriteLine("Reminders checked. " + sent + " notification(s) sent.");
    return 0;
}

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false; // do not disclose "Server: Kestrel" (M14)
    options.Limits.MaxRequestBodySize = 6 * 1024 * 1024; // uploads max 5 MB + form
});

// Production fail-closed checks (M10/M14/H8): refuse to start with a
// configuration that would expose the database, secrets or rate limits.
if (HashPepper.IsProduction)
{
    var problems = new List<string>();
    if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTONEXA_MYSQL_CONNECTION")))
        problems.Add("AUTONEXA_MYSQL_CONNECTION must come from the host secret store");
    if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTONEXA_UPLOAD_DIR")))
        problems.Add("AUTONEXA_UPLOAD_DIR must point outside the web root");
    string allowedHosts = builder.Configuration["AllowedHosts"];
    if (string.IsNullOrWhiteSpace(allowedHosts) || allowedHosts.Trim() == "*")
        problems.Add("AllowedHosts must be the real API domain, not *");
    if (Environment.GetEnvironmentVariable("AUTONEXA_TRUST_PROXY") == "true" &&
        string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTONEXA_TRUSTED_PROXY_IPS")))
        problems.Add("AUTONEXA_TRUST_PROXY=true needs AUTONEXA_TRUSTED_PROXY_IPS (proxy IP/CIDR list)");
    if (Environment.GetEnvironmentVariable("AUTONEXA_SMTP_SSL") == "false")
        problems.Add("AUTONEXA_SMTP_SSL must not be false in production");
    if (problems.Count > 0)
        throw new InvalidOperationException(
            "Production configuration is not safe: " + string.Join("; ", problems) + ".");
}
builder.Services.AddSingleton(db);
builder.Services.AddResponseCompression();
builder.Services.AddHostedService<ReminderService>();

// Rate limits: stop OTP email abuse + password hammering per IP.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsync(
            "{\"error\":\"Too many tries. Please wait a few minutes.\"}", token);
    };
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20, Window = TimeSpan.FromMinutes(5),
                QueueLimit = 0
            }));
    options.AddPolicy("otp", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10, Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0
            }));
    // Global limit for EVERY endpoint (H6): reads/writes 60/min and uploads
    // have separate buckets. Public traffic partitions by IP only.
    // Authenticated traffic partitions by the VALIDATED user id, so a
    // fake/rotating Authorization header can never mint a fresh bucket:
    // an invalid token falls back to the caller's IP bucket.
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        string path = httpContext.Request.Path.Value ?? "";
        bool isUpload = httpContext.Request.Method == "POST" &&
            (path.Contains("/upload") || path.EndsWith("/images") ||
             path == "/api/my/payment-proof");
        bool isWrite = httpContext.Request.Method is "POST" or "PUT" or "DELETE";
        string bucket = isUpload ? "upload" : isWrite ? "write" : "read";
        string ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        string header = httpContext.Request.Headers.Authorization.FirstOrDefault() ?? "";
        string token = header.StartsWith("Bearer ") ? header.Substring(7).Trim() : "";
        var validatedUser = token.Length > 0 ? auth.UserFromToken(token) : null;
        string who = validatedUser != null
            ? "user:" + validatedUser.UserId
            : "ip:" + ip;
        return RateLimitPartition.GetFixedWindowLimiter(bucket + ":" + who,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = bucket == "upload" ? 10 : 60,
                Window = bucket == "upload" ? TimeSpan.FromMinutes(10) : TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

var app = builder.Build();

// Trust proxy headers ONLY from named proxies (H8). Without a known
// proxy list, X-Forwarded-For spoofing would bypass every IP rate limit,
// so ForwardLimit=1 and the known-proxy/network lists are always set.
 // net9+ renamed KnownNetworks/IPNetwork (ASPDEPR005 on net11): use
 // KnownIPNetworks + System.Net.IPNetwork there, old API on net8.
if (Environment.GetEnvironmentVariable("AUTONEXA_TRUST_PROXY") == "true")
{
    var forwarded = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        ForwardLimit = 1
    };
    // Remove ASP.NET default loopback trust: only the named proxies
    // may set X-Forwarded-For, nobody else (H8).
    forwarded.KnownProxies.Clear();
#if NET9_0_OR_GREATER
    forwarded.KnownIPNetworks.Clear();
#else
    forwarded.KnownNetworks.Clear();
#endif
    string trusted = Environment.GetEnvironmentVariable("AUTONEXA_TRUSTED_PROXY_IPS") ?? "";
    foreach (string entry in trusted.Split(',', StringSplitOptions.RemoveEmptyEntries))
    {
        string value = entry.Trim();
        if (value.Contains('/'))
        {
            var parts = value.Split('/');
            if (parts.Length == 2 && IPAddress.TryParse(parts[0], out var networkAddress) &&
                int.TryParse(parts[1], out int prefixLength))
#if NET9_0_OR_GREATER
                forwarded.KnownIPNetworks.Add(
                    new System.Net.IPNetwork(networkAddress, prefixLength));
#else
                forwarded.KnownNetworks.Add(
                    new Microsoft.AspNetCore.HttpOverrides.IPNetwork(networkAddress, prefixLength));
#endif
        }
        else if (IPAddress.TryParse(value, out var address))
            forwarded.KnownProxies.Add(address);
    }
#if NET9_0_OR_GREATER
    if (forwarded.KnownProxies.Count == 0 && forwarded.KnownIPNetworks.Count == 0)
#else
    if (forwarded.KnownProxies.Count == 0 && forwarded.KnownNetworks.Count == 0)
#endif
    {
        forwarded.KnownProxies.Add(IPAddress.Loopback);
        forwarded.KnownProxies.Add(IPAddress.IPv6Loopback);
        Console.WriteLine("[Security] WARNING: AUTONEXA_TRUST_PROXY=true without " +
            "AUTONEXA_TRUSTED_PROXY_IPS. Only loopback proxies are trusted. " +
            "Set the real proxy IP/CIDR before public hosting.");
    }
    app.UseForwardedHeaders(forwarded);
}
if (Environment.GetEnvironmentVariable("AUTONEXA_HTTPS_REDIRECT") == "true")
    app.UseHttpsRedirection();

// Security headers + gzip-friendly cache for public car pictures.
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'none'; frame-ancestors 'none'; base-uri 'none'";
    context.Response.Headers["Permissions-Policy"] =
        "camera=(), microphone=(), geolocation=()";
    bool secureRequest = context.Request.IsHttps ||
        context.Request.Headers["X-Forwarded-Proto"].FirstOrDefault() == "https";
    if (secureRequest || HashPepper.IsProduction)
        context.Response.Headers["Strict-Transport-Security"] =
            "max-age=31536000; includeSubDomains";
    // Audit context: hashed IP + short user-agent for every audit row.
    AuditContext.Set(context.Connection.RemoteIpAddress?.ToString(),
        context.Request.Headers.UserAgent.FirstOrDefault());
    await next();
});
// Car gallery accepts up to 10 pictures x 5 MB in one Admin request, and
// the base64 proof compatibility path needs ~7 MB for a 5 MB file. Raise
// the body limit ONLY for those two upload paths; everything else 6 MB.
app.Use(async (context, next) =>
{
    var feature = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
    if (feature != null && !feature.IsReadOnly && context.Request.Method == "POST")
    {
        string path = context.Request.Path.Value ?? "";
        if ((path.StartsWith("/api/admin/cars/") || path.StartsWith("/api/dealer/cars/")) && path.EndsWith("/images"))
            feature.MaxRequestBodySize = 52 * 1024 * 1024;
        else if (path == "/api/my/payment-proof")
            feature.MaxRequestBodySize = 8 * 1024 * 1024;
    }
    await next();
});
app.UseResponseCompression();
app.UseRateLimiter();

app.Use(async (context, next) =>
{
    try { await next(); }
    catch (BadHttpRequestException)
    {
        if (!context.Response.HasStarted)
        {
            context.Response.StatusCode = 400;
            await context.Response.WriteAsJsonAsync(
                new { error = "Request data is not valid." });
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Unhandled error on {Method} {Path}",
            context.Request.Method, context.Request.Path);
        if (!context.Response.HasStarted)
        {
            context.Response.StatusCode = 500;
            await context.Response.WriteAsJsonAsync(
                new { error = "Server error. Please try again." });
        }
    }
});
app.Use(async (context, next) =>
{
    await next();
    app.Logger.LogInformation("{Method} {Path} -> {Status}",
        context.Request.Method, context.Request.Path, context.Response.StatusCode);
});

// Endpoint groups with rate-limit policies.
var authGroup = app.MapGroup("").RequireRateLimiting("auth");
var otpGroup = app.MapGroup("").RequireRateLimiting("otp");
AuthEndpoints.Map(authGroup, otpGroup, auth);
CatalogueEndpoints.Map(app, db, auth);
BuyerEndpoints.Map(app, db, auth, deals);
DealerEndpoints.Map(app, db, auth, deals);
AdminEndpoints.Map(app, db, auth, deals);
FeatureEndpoints.Map(app, db, auth, deals);
V4Endpoints.Map(app, db, auth);

// Unknown routes answer the same JSON error shape (L3), never HTML.
app.MapFallback(() => Results.Json(
    new { error = "Not found." }, statusCode: StatusCodes.Status404NotFound));

string urls = Environment.GetEnvironmentVariable("AUTONEXA_URLS") ?? "http://0.0.0.0:5080";
Console.WriteLine("==================================================");
Console.WriteLine("  AutoNexa Backend API v4 is running.");
Console.WriteLine("  Listening: " + urls);
Console.WriteLine("  Health check: /api/health (returns only OK)");
Console.WriteLine("  Database: MySQL " + db.DatabaseName + " on " + db.ServerName +
    " (backend only; phone never connects to MySQL)");
Console.WriteLine(db.AnyAdminRow()
    ? "  Admin: exists (single Admin, terminal-created)."
    : "  Admin: NOT created yet. Create it from this terminal (see README).");
Console.WriteLine(emailService.IsConfigured
    ? "  Email OTP: SMTP configured."
    : "  Email OTP: NOT configured. Set AUTONEXA_SMTP_* variables (see README).");
Console.WriteLine("  Press Ctrl+C to stop.");
Console.WriteLine("==================================================");

app.Run(urls);
return 0;
