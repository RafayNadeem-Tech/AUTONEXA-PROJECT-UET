using MailKit;
using MailKit.Security;
using MimeKit;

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
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(string.IsNullOrWhiteSpace(from) ? user : from));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = body };

        Deliver(message);
    }

    // Operator check. No OTP is generated and no message is sent.
    // Returns the port that actually worked, so the start script can
    // set AUTONEXA_SMTP_PORT to the working mode for the backend run.
    public int CheckConnection()
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Email service not configured.");
        return Deliver(null);
    }

    private int Deliver(MimeMessage message)
    {
        // Only the loopback demo mailbox may run without TLS.
        bool localDemo = SslAllowedOff &&
            Environment.GetEnvironmentVariable("AUTONEXA_SMTP_SSL") == "false";
        // Gmail port 465 (direct TLS) is blocked or reset by some
        // networks, antivirus and firewalls. That shows up as an
        // IOException while connecting/authenticating - the connection
        // dropped, Gmail never judged the password. A wrong App
        // Password is different: AuthenticationException / SMTP 535.
        // So: on a connection IOException before sending, fall back
        // from 465 SslOnConnect to 587 StartTls. Never fall back on
        // an authentication rejection (that would mask a wrong
        // Password 3), and never retry after the sending stage starts
        // (the server may already have accepted the OTP email).
        var attempts = new List<(int Port, SecureSocketOptions Mode)>();
        if (localDemo)
            attempts.Add((port, SecureSocketOptions.None));
        else if (port == 465)
        {
            attempts.Add((465, SecureSocketOptions.SslOnConnect));
            attempts.Add((587, SecureSocketOptions.StartTls));
        }
        else
            attempts.Add((port, SecureSocketOptions.StartTls));

        for (int i = 0; i < attempts.Count; i++)
        {
            var (attemptPort, mode) = attempts[i];
            bool lastAttempt = i == attempts.Count - 1;
            using var client = new MailKit.Net.Smtp.SmtpClient { Timeout = 20000 };
            string stage = "connecting";
            try
            {
                client.Connect(host, attemptPort, mode);
                if (!localDemo)
                {
                    stage = "authenticating";
                    client.Authenticate(user, password);
                }
                if (message == null)
                {
                    Console.WriteLine(localDemo
                        ? "Local mailbox connected."
                        : $"SMTP login succeeded on port {attemptPort} ({mode}).");
                    return attemptPort;
                }
                stage = "sending";
                client.Send(message);
                Console.WriteLine($"[Email] SMTP server accepted the message on port {attemptPort} ({mode}). Inbox delivery is not confirmed.");
                return attemptPort;
            }
            catch (Exception ex)
            {
                string detail = ex is MailKit.Net.Smtp.SmtpCommandException smtp
                    ? "SMTP status " + (int)smtp.StatusCode
                    : ex.GetType().Name +
                      (ex.InnerException == null ? "" : " / " + ex.InnerException.GetType().Name);
                Console.WriteLine($"[Email] Failure while {stage} on port {attemptPort} ({mode}): {detail}");
                bool authRejected =
                    ex is AuthenticationException ||
                    (ex is MailKit.Net.Smtp.SmtpCommandException cmd &&
                     (int)cmd.StatusCode == 535);
                if (authRejected)
                {
                    Console.WriteLine("[Email] Gmail rejected the login. Check Password 3 is the " +
                        "16-letter App Password for " + user + ", not the Gmail account password.");
                    throw;
                }
                bool connectionDropped =
                    ex is System.IO.IOException ||
                    ex.InnerException is System.IO.IOException ||
                    ex is System.Net.Sockets.SocketException ||
                    ex.InnerException is System.Net.Sockets.SocketException;
                if (!lastAttempt && connectionDropped && stage != "sending")
                {
                    Console.WriteLine("[Email] Connection dropped before sending " +
                        "(network, firewall or antivirus may block this port). " +
                        $"Trying port {attempts[i + 1].Port} ({attempts[i + 1].Mode})...");
                    continue;
                }
                if (connectionDropped)
                    Console.WriteLine("[Email] Connection dropped - this is a network/TLS/firewall " +
                        "problem, not proof Password 3 is wrong. Check internet, antivirus/" +
                        "firewall SMTP blocking, and that ports 465/587 are allowed.");
                throw;
            }
            finally
            {
                // Failure to close after acceptance must not trigger another OTP.
                if (client.IsConnected)
                    try { client.Disconnect(true); } catch (Exception) { }
            }
        }
        throw new InvalidOperationException("Email delivery failed."); // unreachable
    }
}
