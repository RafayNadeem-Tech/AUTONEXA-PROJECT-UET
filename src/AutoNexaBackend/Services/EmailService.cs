using System.Net;
using System.Net.Mail;

namespace AutoNexaBackend.Services;

// Sends OTP email through SMTP (Gmail App Password or any SMTP server).
// Secrets come ONLY from environment variables on the server - never
// hard-coded, never in the zip:
//   AUTONEXA_SMTP_HOST      e.g. smtp.gmail.com
//   AUTONEXA_SMTP_PORT      e.g. 587
//   AUTONEXA_SMTP_USER      the project Gmail address (see README)
//   AUTONEXA_SMTP_PASSWORD  Gmail App Password (16 characters)
//   AUTONEXA_SMTP_FROM      optional, defaults to SMTP user
// If not configured, IsConfigured is false and the API returns a clear
// "Email service not configured" error. The OTP is NEVER shown in the app.
public class EmailService
{
    // Trim every value: pasted env vars often carry spaces. Gmail App
    // Passwords are shown in 4-letter groups - remove ALL spaces from it.
    private readonly string host = Clean(Environment.GetEnvironmentVariable("AUTONEXA_SMTP_HOST"));
    private readonly string user = Clean(Environment.GetEnvironmentVariable("AUTONEXA_SMTP_USER"));
    private readonly string password = (Environment.GetEnvironmentVariable("AUTONEXA_SMTP_PASSWORD") ?? "")
        .Replace(" ", "").Replace("\t", "").Trim();
    private readonly string from = Clean(Environment.GetEnvironmentVariable("AUTONEXA_SMTP_FROM"));

    private static string Clean(string value) => (value ?? "").Trim();
    private readonly int port = int.TryParse(
        Environment.GetEnvironmentVariable("AUTONEXA_SMTP_PORT"), out var p) ? p : 587;

    // SSL off is allowed ONLY for a local test SMTP sink (localhost).
    // Production or Gmail with SSL off = not configured (fail closed, L5),
    // so OTP codes can never travel in plain text by a config mistake.
    private bool SslAllowedOff =>
        !HashPepper.IsProduction &&
        (host == "127.0.0.1" || host == "localhost");

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(host) &&
        !string.IsNullOrWhiteSpace(user) &&
        !string.IsNullOrWhiteSpace(password) &&
        (Environment.GetEnvironmentVariable("AUTONEXA_SMTP_SSL") != "false" || SslAllowedOff);

    public void SendOtp(string toEmail, string otp, string purpose)
    {
        string subject = purpose == "Login" ? "AutoNexa Login OTP Code"
            : purpose == "DeleteAccount" ? "AutoNexa Delete Account OTP Code"
            : purpose == "PasswordReset" ? "AutoNexa Password Reset OTP Code"
            : "AutoNexa OTP Code";
        string body =
            "Assalam-o-Alaikum,\n\nYour AutoNexa OTP code is: " + otp +
            "\nThis code will expire in 5 minutes.\n" +
            "Never share this code with anyone. AutoNexa staff will never ask for it.\n\n" +
            "If you did not request this, ignore this email.\n\nAutoNexa Team";
        Send(toEmail, subject, body);
    }

    public void SendTest(string toEmail)
        => Send(toEmail, "AutoNexa Test Email",
            "Assalam-o-Alaikum,\n\nAutoNexa email service is working. " +
            "OTP emails will be sent from this address.\n\nAutoNexa Team");

    private void Send(string toEmail, string subject, string body)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Email service not configured.");
        using var message = new MailMessage(
            string.IsNullOrWhiteSpace(from) ? user : from, toEmail);
        message.Subject = subject;
        message.Body = body;
        using var smtp = new SmtpClient(host, port);
        // Port 587 = STARTTLS. Only a localhost test sink may set
        // AUTONEXA_SMTP_SSL=false; production/Gmail always use SSL.
        smtp.EnableSsl = !(Environment.GetEnvironmentVariable("AUTONEXA_SMTP_SSL") == "false" && SslAllowedOff);
        smtp.UseDefaultCredentials = false;
        smtp.Credentials = new NetworkCredential(user, password);
        if (host.Contains("gmail") && password.Length != 16)
            Console.WriteLine("[Email] WARNING: Gmail App Password is not 16 characters. " +
                "OTP will probably fail. Paste the 16-letter App Password with no " +
                "spaces in the SAME PowerShell window that runs the backend.");
        smtp.Timeout = 20000;
        try
        {
            smtp.Send(message);
            Console.WriteLine("[Email] SMTP server accepted the message. Inbox delivery is not confirmed.");
        }
        catch (Exception ex)
        {
            Console.WriteLine("[Email] SMTP send failed to " + host + ":" + port +
                " ssl=" + smtp.EnableSsl + " - " + ex.GetType().Name + ": " + ex.Message +
                (ex.InnerException == null ? "" : " | Inner: " + ex.InnerException.Message));
            throw;
        }
    }
}
