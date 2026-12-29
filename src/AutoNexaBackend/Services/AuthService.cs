using System.Security.Cryptography;
using AutoNexaBackend.Data;

namespace AutoNexaBackend.Services;

// AuthService: Sign Up, OTP, Login, forgot password.
// Admin is created ONLY from the backend terminal (Program.cs command),
// never from the app or a public endpoint.
// Login is two steps: (1) email + strong password, (2) OTP sent to
// that email. Only after OTP does the phone get a session token.
public class AuthService
{
    private readonly DatabaseHelper db;
    private readonly EmailService email;
    public AuthService(DatabaseHelper db, EmailService email)
    {
        this.db = db;
        this.email = email;
    }

    public bool SmtpConfigured => email.IsConfigured;
    public bool AdminSetupComplete => db.AdminSetupComplete();

    // Buyer-safe text: no server setup instructions leak to the app.
    private string EmailNotConfigured =>
        "Email service is not available right now. Please try again later or contact support.";

    // ---- Terminal ONLY: create the single Admin (called from Program.cs) ----
    // There is NO HTTP endpoint for this. The person must have server access
    // and set the password in an environment variable (never in code/zip).
    public (bool Ok, string Message) CreateAdminFromTerminal(
        string fullName, string emailAddress, string phone, string password)
    {
        if (db.AnyAdminRow())
            return (false, "An Admin account already exists. Only one Admin is allowed.");
        var check = ValidateNewAccount(fullName, emailAddress, phone, password, password);
        if (check != null) return (false, check);
        if (db.EmailExists(emailAddress))
            return (false, "This email is already registered as a user. Use a different email for Admin.");
        int userId = db.InsertUser(fullName, emailAddress, phone, password, "Admin", verified: true);
        db.Audit(userId, "AdminCreatedFromTerminal", "Single Admin created from server terminal");
        return (true, "Admin created for " + emailAddress.Trim().ToLowerInvariant() +
            ". Login in the app with this email + password; an OTP will be emailed.");
    }

    // ---- Terminal ONLY: Admin password recovery ----
    public (bool Ok, string Message) ResetAdminPasswordFromTerminal(string emailAddress, string newPassword)
    {
        var user = db.GetUserByEmail(emailAddress ?? "");
        if (user == null || user.Role != "Admin")
            return (false, "No Admin account found with this email.");
        string weak = PasswordPolicy.Describe(newPassword, user.Email, user.FullName);
        if (weak != "") return (false, weak);
        db.UpdatePassword(user.UserId, newPassword); // also revokes all sessions
        db.Audit(user.UserId, "AdminPasswordResetFromTerminal", "Admin password reset from server terminal");
        return (true, "Admin password reset. All old sessions are logged out.");
    }

    // ---- Normal sign up: always Buyer. Admin promotes to Dealer. ----
    public (bool Ok, string Message, string AttemptId) SignUp(
        string fullName, string emailAddress, string phone, string password, string confirmPassword,
        string cnic = null, string referralCode = null)
    {
        if (!email.IsConfigured) return (false, EmailNotConfigured, null);
        var check = ValidateNewAccount(fullName, emailAddress, phone, password, confirmPassword);
        if (check != null) return (false, check, null);
        if (!string.IsNullOrWhiteSpace(cnic) && !CnicHelper.IsValid(cnic))
            return (false, "CNIC format is not correct. Use 13 digits with dashes.", null);
        // No account/CNIC enumeration (M3): same reply + a random attempt
        // id whether the email/CNIC is new, taken, or squatted. Unverified
        // squatters expire after 72 hours and release both.
        const string generic = "Check your email for the signup code. If it does not arrive, try Resend OTP. " +
            "Enter the OTP to activate your account. If you already have an account, please login.";
        string fakeAttempt = PasswordHasher.NewSessionToken();
        db.ExpireUnverifiedUsers();
        // Dummy PBKDF2 on taken email/CNIC so response timing cannot
        // reveal that the account exists (new signups hash a password).
        if (db.EmailExists(emailAddress))
        {
            PasswordHasher.DummyCheck(password);
            return (true, generic, fakeAttempt);
        }
        if (!string.IsNullOrWhiteSpace(cnic) &&
            db.CnicHashUsedByOther(CnicHelper.Hash(cnic), 0))
        {
            PasswordHasher.DummyCheck(password);
            return (true, generic, fakeAttempt);
        }
        int userId;
        try { userId = db.InsertUser(fullName, emailAddress, phone, password, "Buyer", verified: false); }
        catch
        {
            PasswordHasher.DummyCheck(password);
            return (true, generic, fakeAttempt);
        }
        if (!string.IsNullOrWhiteSpace(cnic))
            db.SubmitCnic(userId, CnicHelper.Hash(cnic), CnicHelper.Mask(cnic));
        if (!string.IsNullOrWhiteSpace(referralCode))
        {
            var referrer = db.GetUserByReferralCode(referralCode);
            if (referrer != null && referrer.UserId != userId)
            {
                db.SetReferredBy(userId, referrer.UserId);
                db.Notify(referrer.UserId,
                    "A new user joined AutoNexa with your referral code. Benefit status: recorded (no cash is promised).",
                    "Info");
            }
        }
        string attemptId = db.CreateAuthAttempt(userId, "SignUp");
        SendOtp(userId, emailAddress, "SignUp", generic, attemptId);
        db.Audit(userId, "OtpRequested", "SignUp OTP requested");
        // Same status/message/attempt shape whether the email was new,
        // already registered, or SMTP just failed: no existence leak.
        // The real attempt id still lets the new user tap Resend OTP
        // when email recovers; a taken email gets a fake attempt and
        // resend stays generic. (Login keeps its explicit email-fail
        // message: the password was already verified there.)
        return (true, generic, attemptId);
    }

    private string ValidateNewAccount(string fullName, string emailAddress, string phone,
        string password, string confirmPassword)
    {
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Trim().Length < 3 || fullName.Length > 80)
            return "Please enter your full name (3 to 80 characters).";
        if (!IsValidEmail(emailAddress) || emailAddress.Length > 120)
            return "Please enter a correct email, for example name@gmail.com";
        string digits = new string((phone ?? "").Where(char.IsDigit).ToArray());
        if (digits.Length < 10 || digits.Length > 15)
            return "Please enter a correct phone number with country code, for example +92 300 1234567.";
        if ((password ?? "").Length > 128) return "Password is too long (maximum 128 characters).";
        if (password != confirmPassword) return "Passwords do not match.";
        string weak = PasswordPolicy.Describe(password, emailAddress, fullName);
        return weak == "" ? null : weak;
    }

    // Resend rules (H1/H7):
    // - Login/DeleteAccount: ONLY inside the password-verified attempt.
    //   No attempt id = generic reply, no email, no OTP row created.
    // - SignUp/PasswordReset: unauthenticated, but each request is its
    //   own attempt, per-account caps apply, and it never invalidates
    //   another attempt's code.
    public (bool Ok, string Message, string AttemptId) ResendOtp(
        string emailAddress, string purpose, string attemptId = null)
    {
        const string generic = "Check your inbox and spam folder for a new code. If needed, wait a minute before retrying.";
        string fakeAttempt = PasswordHasher.NewSessionToken();
        var user = db.GetUserByEmail(emailAddress ?? "");
        if (user == null || !user.IsActive) return (true, generic, fakeAttempt);
        if (purpose == "SignUp" && user.IsEmailVerified) return (true, generic, fakeAttempt);
        if (purpose == "PasswordReset" && user.Role == "Admin") return (true, generic, fakeAttempt);
        if (purpose is "Login" or "DeleteAccount")
        {
            if (!db.IsAuthAttemptValid(attemptId, user.UserId, purpose))
                return (true, generic, fakeAttempt); // no OTP created (H1)
            if (!email.IsConfigured || db.OtpCapReached(user.UserId))
                return (false, "Cannot send another OTP right now. Please try later.", attemptId);
            var (canResend, wait) = db.TryMarkAttemptResent(attemptId);
            if (!canResend)
                return (false, $"Please wait {wait} seconds before requesting another OTP.", attemptId);
            var sent = SendOtp(user.UserId, emailAddress, purpose, "New OTP sent. Check your email.", attemptId);
            if (sent.Item1)
                db.Audit(user.UserId, "OtpResent", purpose + " OTP resent inside verified attempt");
            return (sent.Item1, sent.Item2, attemptId);
        }
        // SignUp / PasswordReset with a supplied valid attempt: resend in it.
        if (!string.IsNullOrWhiteSpace(attemptId) &&
            db.IsAuthAttemptValid(attemptId, user.UserId, purpose))
        {
            var (canResend, _) = db.TryMarkAttemptResent(attemptId);
            if (!canResend || db.OtpCapReached(user.UserId) || !email.IsConfigured)
                return (true, generic, attemptId);
            SendOtp(user.UserId, emailAddress, purpose, generic, attemptId);
            db.Audit(user.UserId, "OtpResent", purpose + " OTP resent");
            return (true, generic, attemptId);
        }
        if (db.OtpCapReached(user.UserId) || !email.IsConfigured)
            return (true, generic, fakeAttempt);
        string newAttempt = db.CreateAuthAttempt(user.UserId, purpose);
        SendOtp(user.UserId, emailAddress, purpose, generic, newAttempt);
        db.Audit(user.UserId, "OtpRequested", purpose + " OTP requested");
        return (true, generic, newAttempt);
    }

    // ---- Forgot password (Buyer/Dealer): email OTP -> new password ----
    // Admin recovery is terminal-only, so no OTP is sent for Admin here.
    public (bool Ok, string Message, string AttemptId) ForgotPassword(string emailAddress)
        => ResendOtp(emailAddress, "PasswordReset");

    public (bool Ok, string Message) ResetPassword(string emailAddress, string otp,
        string newPassword, string attemptId = null)
    {
        var user = db.GetUserByEmail(emailAddress ?? "");
        if (user == null || user.Role == "Admin" || !user.IsActive ||
            !db.IsAuthAttemptValid(attemptId, user.UserId, "PasswordReset"))
            return (false, "OTP is wrong or expired. Please request a new OTP.");
        if ((newPassword ?? "").Length > 128) return (false, "Password is too long (maximum 128 characters).");
        string weak = PasswordPolicy.Describe(newPassword, user.Email, user.FullName);
        if (weak != "") return (false, weak);
        string result = db.CheckOtp(user.UserId, PasswordHasher.HashOtp((otp ?? "").Trim()),
            "PasswordReset", DatabaseHelper.AttemptHashOf(attemptId));
        if (result != "OK")
        {
            db.Audit(user.UserId, "OtpVerifyFailed", "PasswordReset OTP failed: " + result);
            return (false, OtpError(result));
        }
        db.ConsumeAuthAttempt(attemptId);
        db.UpdatePassword(user.UserId, newPassword); // revokes every session
        db.Audit(user.UserId, "PasswordReset", "Password reset with email OTP; sessions revoked");
        db.Notify(user.UserId, "Your password was reset. Login with the new password.", "Info");
        return (true, "Password reset. Please login with your new password.");
    }

    private (bool Ok, string Message) SendOtp(int userId, string emailAddress, string purpose,
        string okMessage, string attemptId = null)
    {
        string otp = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        db.SaveOtp(userId, PasswordHasher.HashOtp(otp), purpose,
            DateTime.UtcNow.AddMinutes(5), DatabaseHelper.AttemptHashOf(attemptId));
        try
        {
            email.SendOtp(emailAddress.Trim().ToLowerInvariant(), otp, purpose);
            return (true, okMessage);
        }
        catch (Exception ex)
        {
            // Log reason for server admin (never log the OTP itself).
            Console.WriteLine("[Email] OTP send failed: " + ex.GetType().Name + " - " + ex.Message + " | Inner: " + (ex.InnerException == null ? "none" : ex.InnerException.Message));
            // OTP is never returned to the app, even when email fails.
            return (false, "OTP email could not be sent right now. Please try Resend OTP in a few minutes.");
        }
    }

    public (bool Ok, string Message) VerifySignUpOtp(string emailAddress, string otp,
        string attemptId = null)
    {
        var user = db.GetUserByEmail(emailAddress ?? "");
        if (user == null || !db.IsAuthAttemptValid(attemptId, user.UserId, "SignUp"))
            return (false, "OTP is wrong or expired. Please request a new OTP.");
        string result = db.CheckOtp(user.UserId, PasswordHasher.HashOtp((otp ?? "").Trim()),
            "SignUp", DatabaseHelper.AttemptHashOf(attemptId));
        if (result == "OK")
        {
            db.ConsumeAuthAttempt(attemptId);
            db.MarkEmailVerified(user.UserId);
            db.Audit(user.UserId, "EmailVerified", "SignUp OTP verified");
            db.Notify(user.UserId, "Your AutoNexa email is verified. Welcome!", "Info");
            return (true, "Email verified. Now you can login.");
        }
        return (false, OtpError(result));
    }

    // Login step 1: password check + account/IP lockout, then OTP email
    // bound to a fresh attempt id. Generic error + dummy PBKDF2 for
    // unknown emails: never reveal whether the email exists (M3).
    public (bool Ok, string Message, string AttemptId) LoginStep1(
        string emailAddress, string password, string ipAddress = null)
    {
        const string generic = "Email or password is incorrect.";
        if ((password ?? "").Length > 128)
        {
            PasswordHasher.DummyCheck(password);
            return (false, generic, null);
        }
        var user = db.GetUserByEmail(emailAddress ?? "");
        if (user == null || !user.IsActive)
        {
            PasswordHasher.DummyCheck(password);
            db.Audit(null, "LoginFailed", "Login failed for unknown/inactive email");
            return (false, generic, null);
        }
        string ipHash = string.IsNullOrWhiteSpace(ipAddress)
            ? "" : HashPepper.Hmac("ip", ipAddress.Trim());
        if (db.IsIpLockedForUser(user.UserId, ipHash))
        {
            PasswordHasher.DummyCheck(password);
            db.Audit(user.UserId, "LoginBlockedIpLock", "Login blocked by account+IP lockout");
            return (false, "Too many wrong tries from this network. Please try again in a few minutes.", null);
        }
        if (!PasswordHasher.CheckPassword(password ?? "", user.PasswordHash, user.Salt))
        {
            db.RecordFailedLoginIp(user.UserId, ipHash);
            db.Audit(user.UserId, "LoginFailed", "Wrong password");
            if (db.IsIpLockedForUser(user.UserId, ipHash))
                db.Notify(user.UserId,
                    "Security alert: login was locked for 15 minutes on one network after " +
                    "5 wrong passwords. If this was not you, change your password.",
                    "Warning");
            return (false, generic, null);
        }
        if (!user.IsEmailVerified)
            return (false, "Email is not verified yet. Please verify the sign-up OTP first.", null);
        if (!email.IsConfigured) return (false, EmailNotConfigured, null);
        if (db.OtpCapReached(user.UserId))
            return (false, "Too many OTP emails were sent to this account. Please wait and try again later.", null);
        db.ResetFailedLoginsIp(user.UserId, ipHash);
        string attemptId = db.CreateAuthAttempt(user.UserId, "Login");
        var sent = SendOtp(user.UserId, emailAddress, "Login",
            "Password correct. OTP sent to your email - enter it to finish login.", attemptId);
        db.Audit(user.UserId, "OtpRequested", "Login OTP requested after password check");
        return (sent.Ok, sent.Message, attemptId);
    }

    // Login step 2: OTP + the password-verified attempt id, then a
    // 24-hour sliding session (7-day absolute cap, M9). OTP alone,
    // without the attempt id from step 1, can never get a session (H1).
    public (bool Ok, string Message, string Token, UserRow User) LoginStep2(
        string emailAddress, string otp, string attemptId = null)
    {
        var user = db.GetUserByEmail(emailAddress ?? "");
        if (user == null || !db.IsAuthAttemptValid(attemptId, user.UserId, "Login"))
            return (false, "OTP is wrong or expired. Please login again.", null, null);
        if (!user.IsActive) return (false, "Your account is deactivated. Please contact admin.", null, null);
        string result = db.CheckOtp(user.UserId, PasswordHasher.HashOtp((otp ?? "").Trim()),
            "Login", DatabaseHelper.AttemptHashOf(attemptId));
        if (result != "OK")
        {
            db.Audit(user.UserId, "OtpVerifyFailed", "Login OTP failed: " + result);
            return (false, OtpError(result), null, null);
        }
        db.ConsumeAuthAttempt(attemptId);
        string token = PasswordHasher.NewSessionToken();
        db.SaveSession(user.UserId, PasswordHasher.HashToken(token), DateTime.UtcNow.AddHours(24));
        db.Audit(user.UserId, "LoginSuccess", "Login completed with password + OTP");
        return (true, "Welcome, " + user.FullName + "!", token, user);
    }

    public void Logout(string token)
    {
        if (!string.IsNullOrWhiteSpace(token)) db.DeleteSession(PasswordHasher.HashToken(token));
    }

    public UserRow UserFromToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var user = db.GetUserBySessionTokenHash(PasswordHasher.HashToken(token));
        return user != null && user.IsActive ? user : null;
    }

    public (bool Ok, string Message) ChangePassword(UserRow user, string oldPassword, string newPassword)
    {
        if (user == null) return (false, "Please login first.");
        if ((oldPassword ?? "").Length > 128 || (newPassword ?? "").Length > 128)
            return (false, "Password is too long (maximum 128 characters).");
        var fresh = db.GetUserById(user.UserId);
        if (!PasswordHasher.CheckPassword(oldPassword ?? "", fresh.PasswordHash, fresh.Salt))
            return (false, "Old password is wrong.");
        string weak = PasswordPolicy.Describe(newPassword, fresh.Email, fresh.FullName);
        if (weak != "") return (false, weak);
        db.UpdatePassword(user.UserId, newPassword);
        db.Audit(user.UserId, "PasswordChanged", "Password changed; all sessions revoked");
        return (true, "Password changed. For safety, all devices are logged out. Please login again.");
    }

    public (bool Ok, string Message) SendTestEmail(UserRow admin)
    {
        if (admin == null || admin.Role != "Admin") return (false, "Only Admin can send a test email.");
        if (!email.IsConfigured) return (false, EmailNotConfigured);
        try
        {
            email.SendTest(admin.Email);
            return (true, "Test email sent to " + admin.Email + ". Check inbox and spam folder.");
        }
        catch (Exception ex) { Console.WriteLine("[Email] Test send failed: " + ex.GetType().Name + " - " + ex.Message + " | Inner: " + (ex.InnerException == null ? "none" : ex.InnerException.Message)); return (false, "Test email failed. Check SMTP host, user and App Password on the server."); }
    }

    // CNIC submit from Profile (also possible at sign up).
    // Only hash + masked value are stored; Admin sees masked only.
    public (bool Ok, string Message) SubmitCnic(UserRow user, string cnic)
    {
        if (user == null) return (false, "Please login first.");
        if (!CnicHelper.IsValid(cnic))
            return (false, "CNIC format is not correct. Use 13 digits with dashes.");
        string hash = CnicHelper.Hash(cnic);
        if (db.CnicHashUsedByOther(hash, user.UserId))
            return (false, "This CNIC cannot be used on this account. Contact support if this is a mistake.");
        db.SubmitCnic(user.UserId, hash, CnicHelper.Mask(cnic));
        return (true, "CNIC submitted (" + CnicHelper.Mask(cnic) + "). Format checked; Admin will review it. This is not a NADRA check.");
    }


    // ---- Account deletion: password + emailed OTP + typed DELETE ----
    public (bool Ok, string Message, string AttemptId) RequestDeleteOtp(UserRow user, string password)
    {
        if (user == null) return (false, "Please login first.", null);
        if (user.Role == "Admin")
            return (false, "The single Admin account cannot be deleted in the app. " +
                "Admin recovery is terminal-only (see README).", null);
        if ((password ?? "").Length > 128) return (false, "Password is wrong.", null);
        var fresh = db.GetUserById(user.UserId);
        if (!PasswordHasher.CheckPassword(password ?? "", fresh.PasswordHash, fresh.Salt))
            return (false, "Password is wrong.", null);
        string blocker = db.AccountDeletionBlocker(user.UserId);
        if (blocker != null) return (false, blocker, null);
        if (!email.IsConfigured) return (false, EmailNotConfigured, null);
        if (db.OtpCapReached(user.UserId))
            return (false, "Too many OTP emails were sent to this account. Please wait and try again later.", null);
        string attemptId = db.CreateAuthAttempt(user.UserId, "DeleteAccount");
        var sent = SendOtp(user.UserId, fresh.Email, "DeleteAccount",
            "Delete OTP sent to your email. Enter it with DELETE to permanently delete your account.",
            attemptId);
        db.Audit(user.UserId, "OtpRequested", "DeleteAccount OTP requested after password check");
        return (sent.Ok, sent.Message, attemptId);
    }

    public (bool Ok, string Message) DeleteAccount(UserRow user, string password, string otp,
        string confirm, string attemptId = null)
    {
        if (user == null) return (false, "Please login first.");
        if (user.Role == "Admin")
            return (false, "The single Admin account cannot be deleted in the app.");
        if ((confirm ?? "").Trim() != "DELETE")
            return (false, "Type DELETE to confirm account deletion.");
        if ((password ?? "").Length > 128) return (false, "Password is wrong.");
        var fresh = db.GetUserById(user.UserId);
        if (!PasswordHasher.CheckPassword(password ?? "", fresh.PasswordHash, fresh.Salt))
            return (false, "Password is wrong.");
        string blocker = db.AccountDeletionBlocker(user.UserId);
        if (blocker != null) return (false, blocker);
        if (!db.IsAuthAttemptValid(attemptId, user.UserId, "DeleteAccount"))
            return (false, "OTP is wrong or expired. Please request a new OTP.");
        string result = db.CheckOtp(user.UserId, PasswordHasher.HashOtp((otp ?? "").Trim()),
            "DeleteAccount", DatabaseHelper.AttemptHashOf(attemptId));
        if (result != "OK") return (false, OtpError(result));
        db.ConsumeAuthAttempt(attemptId);
        var proofPaths = db.DeleteAccountData(user.UserId);
        foreach (string path in proofPaths)
        {
            // StoredPath is relative to the upload root, not the working folder.
            FileStorage.DeleteStored(path); // safe path + best-effort delete
        }
        return (true, "Your account and personal data have been deleted. " +
            "Payment records that must be kept are anonymised.");
    }

    private static string OtpError(string result) => result switch
    {
        "WRONG" => "Wrong OTP. Please check your email and try again.",
        "EXPIRED" => "OTP expired (5 minutes). Please resend OTP.",
        "TOO_MANY" => "Too many wrong tries. Please resend a new OTP.",
        _ => "No OTP found. Please resend OTP."
    };

    private static bool IsValidEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        email = email.Trim();
        int at = email.IndexOf('@');
        return at > 0 && at == email.LastIndexOf('@') && at < email.Length - 3
            && email.Substring(at).Contains('.') && !email.Contains(' ')
            && !email.StartsWith('.') && !email.EndsWith('.');
    }
}
