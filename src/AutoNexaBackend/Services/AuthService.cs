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

    // LOCAL TEST ONLY: when AUTONEXA_LOCAL_TEST_OTP=true, OTPs for
    // seeded SAMPLE accounts (fictional @sample.autonexa.test emails)
    // are printed to the backend console instead of emailed, because
    // those addresses cannot receive mail. Never in Production, never
    // for a real account, never shown in the app. Turn the flag OFF
    // for any real use.
    public static bool LocalTestOtpEnabled =>
        Environment.GetEnvironmentVariable("AUTONEXA_LOCAL_TEST_OTP") == "true" &&
        !HashPepper.IsProduction;
    public static bool IsSampleAccount(string emailAddress) =>
        (emailAddress ?? "").Trim().ToLowerInvariant()
            .EndsWith("@sample.autonexa.test");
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

    // ---- Terminal ONLY: create the sample test Buyer (Program.cs) ----
    // For checking features after a fresh clone. The email and password
    // are chosen at setup time on the laptop and passed by environment
    // variable; NOTHING about this account is stored in the repo, and
    // login still needs the password + emailed OTP like any buyer.
    // Name/phone are clearly fictional. Safe to run again: an existing
    // Buyer is kept as-is; the password changes only when resetPassword
    // is explicitly true (script switch + typed confirmation).
    public (bool Ok, string Message) CreateTestBuyerFromTerminal(
        string emailAddress, string password, bool resetPassword)
    {
        const string testName = "Test Buyer (Sample)";
        const string testPhone = "+92 300 0000000"; // fictional sample number
        var check = ValidateNewAccount(testName, emailAddress, testPhone, password, password);
        if (check != null) return (false, check);
        string email = emailAddress.Trim().ToLowerInvariant();
        var existing = db.GetUserByEmail(email);
        if (existing != null)
        {
            // Only the sample account itself may be reused/reset. A real
            // Buyer/Admin/Dealer account is never touched by test setup.
            if (existing.Role != "Buyer" || existing.FullName != testName)
                return (false, "This email already belongs to a " + existing.Role +
                    " account. Choose a different email for the test buyer.");
            if (resetPassword)
            {
                db.UpdatePassword(existing.UserId, password); // revokes sessions
                db.MarkEmailVerified(existing.UserId);
                db.SetUserActive(existing.UserId, true);
                // Sample identity status so Join Deal can be checked.
                // No CNIC is stored and NADRA is not claimed live.
                db.SetIdentityStatus(existing.UserId, "Verified");
                db.Audit(existing.UserId, "TestBuyerPasswordResetFromTerminal",
                    "Test buyer password reset from server terminal");
                return (true, "Test buyer already existed; password reset for " + email +
                    ". Login in the app with this email + new password; an OTP will be emailed.");
            }
            db.MarkEmailVerified(existing.UserId);
            db.SetUserActive(existing.UserId, true);
            db.SetIdentityStatus(existing.UserId, "Verified");
            return (true, "Test buyer already exists for " + email +
                "; password unchanged. Re-run with the reset switch only if you forgot it.");
        }
        int userId = db.InsertUser(testName, email, testPhone, password, "Buyer", verified: true);
        db.SetIdentityStatus(userId, "Verified"); // sample only, see above
        db.Audit(userId, "TestBuyerCreatedFromTerminal",
            "Sample test buyer created from server terminal for feature checking");
        return (true, "Test buyer created for " + email +
            ". Login in the app with this email + password; an OTP will be emailed.");
    }

    // ---- Terminal ONLY: create one seeded SAMPLE account ----
    // Used by 5-SETUP-TEST-DATA.ps1 for Admin/feature checking:
    // approved dealer, pending dealer, verified/pending/inactive/new
    // buyers. Email must be a fictional @sample.autonexa.test address;
    // password is generated locally by the setup script and passed by
    // environment variable (never stored in the repo). Re-running
    // resets the sample account to the requested state + password, so
    // TEST-ACCOUNTS.txt always matches. A real account is never touched:
    // existing user must already be a sample account with same name.
    public (bool Ok, string Message) CreateSampleAccountFromTerminal(
        string emailAddress, string password, string fullName, string role,
        string identityStatus, bool isActive, bool emailVerified)
    {
        string email = (emailAddress ?? "").Trim().ToLowerInvariant();
        // Fictional sample emails, except the ONE main sample Dealer
        // may use a real email chosen at setup (-DealerEmail) so OTP
        // can arrive by email later. Password still setup-generated.
        if (!IsSampleAccount(email) && role != "Dealer")
            return (false, "Sample accounts must use a @sample.autonexa.test email.");
        if (role is not ("Buyer" or "Dealer"))
            return (false, "Sample role must be Buyer or Dealer.");
        if (identityStatus is not ("Verified" or "Pending" or "NotSubmitted"))
            return (false, "Sample identity status is not valid.");
        const string samplePhone = "+92 300 0000000"; // fictional
        var check = ValidateNewAccount(fullName, email, samplePhone, password, password);
        if (check != null) return (false, check);
        var existing = db.GetUserByEmail(email);
        int userId;
        if (existing != null)
        {
            if (existing.FullName != fullName)
                return (false, "This sample email belongs to a different account. Not touched.");
            userId = existing.UserId;
            db.UpdatePassword(userId, password); // revokes sessions
            if (existing.Role != role) db.SetUserRole(userId, role);
        }
        else
        {
            userId = db.InsertUser(fullName, email, samplePhone, password, role,
                verified: emailVerified);
        }
        if (emailVerified) db.MarkEmailVerified(userId);
        // Sample CNIC hash/mask so Admin Pending -> Verify works like a
        // real submission. Fictional number, masked display only.
        if (identityStatus is "Pending" or "Verified")
        {
            string sampleCnic = "35202" + (1000000 + userId).ToString() + "1";
            db.SubmitCnic(userId, CnicHelper.Hash(sampleCnic), CnicHelper.Mask(sampleCnic), CnicHelper.Format(sampleCnic));
        }
        db.SetIdentityStatus(userId, identityStatus);
        db.SetUserActive(userId, isActive);
        db.Audit(userId, "SampleAccountSeededFromTerminal",
            "Sample " + role + " seeded for feature checking, identity " + identityStatus);
        return (true, "Sample account ready: " + email + " (" + role +
            ", identity " + identityStatus + (isActive ? "" : ", inactive") + ").");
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
            return (false, "CNIC is not correct. Type 13 digits only, for example 35202-1234567-1.", null);
        // No account/CNIC enumeration (M3): same reply + a random attempt
        // id whether the email/CNIC is new, taken, or squatted. Unverified
        // squatters expire after 72 hours and release both.
        const string generic = "Check your email for the signup code. If it does not arrive, try Resend OTP. " +
            "Enter the OTP to activate your account. If you already have an account, please login.";
        string fakeAttempt = PasswordHasher.NewSessionToken();
        db.ExpireUnverifiedUsers();
        // Existing email: normally the same generic reply + fake attempt
        // (no existence leak). ONE exception: the account is still
        // unverified, active, not Admin, and the typed password matches
        // the stored hash. That person already knows the password, so
        // sending a fresh signup OTP reveals nothing new and fixes the
        // "signed up once, code never arrived, retry does nothing" trap.
        // Wrong password / verified / Admin / inactive stay generic.
        var existing = db.GetUserByEmail(emailAddress);
        if (existing != null)
        {
            bool retry = !existing.IsEmailVerified && existing.IsActive
                && existing.Role != "Admin"
                && PasswordHasher.CheckPassword(password, existing.PasswordHash, existing.Salt);
            if (!retry || db.OtpCapReached(existing.UserId))
            {
                // Server-side branch log only; the client reply is
                // identical either way and no email is written here.
                Console.WriteLine("[Auth] Signup for existing email; no OTP sent" +
                    (retry ? " (OTP cap reached)." : "."));
                PasswordHasher.DummyCheck(password);
                return (true, generic, fakeAttempt);
            }
            string retryAttempt = db.CreateAuthAttempt(existing.UserId, "SignUp");
            var retrySent = SendOtp(existing.UserId, emailAddress, "SignUp", generic, retryAttempt);
            db.Audit(existing.UserId, retrySent.Ok ? "OtpRequested" : "OtpEmailFailed",
                "SignUp OTP re-requested for unverified account after password match");
            return (true, generic, retryAttempt);
        }
        if (!string.IsNullOrWhiteSpace(cnic) &&
            db.CnicHashUsedByOther(CnicHelper.Hash(cnic), 0))
        {
            Console.WriteLine("[Auth] Signup with CNIC already in use; no OTP sent.");
            PasswordHasher.DummyCheck(password);
            return (true, generic, fakeAttempt);
        }
        int userId;
        try { userId = db.InsertUser(fullName, emailAddress, phone, password, "Buyer", verified: false); }
        catch
        {
            Console.WriteLine("[Auth] Signup insert failed; no OTP sent.");
            PasswordHasher.DummyCheck(password);
            return (true, generic, fakeAttempt);
        }
        if (!string.IsNullOrWhiteSpace(cnic))
            db.SubmitCnic(userId, CnicHelper.Hash(cnic), CnicHelper.Mask(cnic), CnicHelper.Format(cnic));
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
        var sent = SendOtp(userId, emailAddress, "SignUp", generic, attemptId);
        db.Audit(userId, sent.Ok ? "OtpRequested" : "OtpEmailFailed",
            "SignUp OTP requested" + (sent.Ok ? "" : " (email send failed)"));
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
        if (user == null || !user.IsActive)
        {
            Console.WriteLine("[Auth] " + purpose +
                " OTP not sent: email is unknown or account is inactive.");
            return (true, generic, fakeAttempt);
        }
        if (purpose == "SignUp" && user.IsEmailVerified) return (true, generic, fakeAttempt);
        if (purpose == "PasswordReset" && user.Role == "Admin")
        {
            Console.WriteLine("[Auth] PasswordReset OTP not sent: Admin recovery is terminal-only.");
            return (true, generic, fakeAttempt);
        }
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
            var (canResend, waitSeconds) = db.TryMarkAttemptResent(attemptId);
            if (!canResend)
                return (false, $"Please wait {waitSeconds} seconds before requesting another OTP.", attemptId);
            if (db.OtpCapReached(user.UserId))
                return (false, "Too many OTP codes were sent to this account. Please wait and try again later.", attemptId);
            if (!email.IsConfigured &&
                !(LocalTestOtpEnabled && IsSampleAccount(emailAddress)))
                return (false, EmailNotConfigured, attemptId);
            var resent = SendOtp(user.UserId, emailAddress, purpose, generic, attemptId);
            db.Audit(user.UserId, resent.Ok ? "OtpResent" : "OtpEmailFailed",
                purpose + " OTP resent" + (resent.Ok ? "" : " (email send failed)"));
            return (resent.Ok, resent.Ok ? generic : resent.Message, attemptId);
        }
        if (db.OtpCapReached(user.UserId) ||
            (!email.IsConfigured &&
             !(LocalTestOtpEnabled && IsSampleAccount(emailAddress))))
        {
            Console.WriteLine("[Auth] " + purpose + " OTP not sent: " +
                (db.OtpCapReached(user.UserId)
                    ? "OTP cap reached for this account."
                    : "SMTP is not configured."));
            return (true, generic, fakeAttempt);
        }
        string newAttempt = db.CreateAuthAttempt(user.UserId, purpose);
        var sentNew = SendOtp(user.UserId, emailAddress, purpose, generic, newAttempt);
        db.Audit(user.UserId, sentNew.Ok ? "OtpRequested" : "OtpEmailFailed",
            purpose + " OTP requested" + (sentNew.Ok ? "" : " (email send failed)"));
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
        if (LocalTestOtpEnabled && IsSampleAccount(emailAddress))
        {
            Console.WriteLine("[LocalTestOtp] " + purpose + " OTP for sample account " +
                emailAddress.Trim().ToLowerInvariant() + " is " + otp +
                " (local test only, expires in 5 minutes)");
            return (true, okMessage);
        }
        try
        {
            email.SendOtp(emailAddress.Trim().ToLowerInvariant(), otp, purpose);
            return (true, okMessage);
        }
        catch (Exception ex)
        {
            // Log reason for server admin (never log the OTP itself).
            Console.WriteLine("[Email] OTP delivery failed: " + ex.GetType().Name);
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
        if (!email.IsConfigured &&
            !(LocalTestOtpEnabled && IsSampleAccount(emailAddress)))
            return (false, EmailNotConfigured, null);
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
    // Full CNIC stored for Admin verification; Admin list shows full CNIC.
    public (bool Ok, string Message) SubmitCnic(UserRow user, string cnic)
    {
        if (user == null) return (false, "Please login first.");
        if (!CnicHelper.IsValid(cnic))
            return (false, "CNIC is not correct. Type 13 digits only, for example 35202-1234567-1.");
        string hash = CnicHelper.Hash(cnic);
        if (db.CnicHashUsedByOther(hash, user.UserId))
            return (false, "This CNIC cannot be used on this account. Contact support if this is a mistake.");
        db.SubmitCnic(user.UserId, hash, CnicHelper.Mask(cnic), CnicHelper.Format(cnic));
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
