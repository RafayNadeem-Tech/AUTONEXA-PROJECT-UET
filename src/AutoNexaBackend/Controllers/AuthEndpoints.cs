using AutoNexaBackend.Services;

namespace AutoNexaBackend.Controllers;

// Module 1: sign up, email OTP, login, forgot password, logout.
// NO Admin creation endpoint exists. Admin is terminal-only (README).
// Every OTP step carries an attemptId: Login/Delete attempts are created
// only after the password check, so OTP alone never gets a session (H1).
public static class AuthEndpoints
{
    public record SignUpRequest(string FullName, string Email, string PhoneNumber,
        string Password, string ConfirmPassword, string Cnic = null, string ReferralCode = null);
    public record OtpRequest(string Email, string Otp, string AttemptId = null);
    public record ResendRequest(string Email, string Purpose, string AttemptId = null);
    public record LoginRequest(string Email, string Password);
    public record ChangePasswordRequest(string OldPassword, string NewPassword);
    public record DeleteOtpRequest(string Password);
    public record DeleteAccountRequest(string Password, string Otp, string Confirm,
        string AttemptId = null);
    public record ForgotPasswordRequest(string Email);
    public record ResetPasswordRequest(string Email, string Otp, string NewPassword,
        string AttemptId = null);

    public static void Map(IEndpointRouteBuilder app, IEndpointRouteBuilder otpApp, AuthService auth)
    {
        app.MapPost("/api/auth/signup", (SignUpRequest req) =>
        {
            if (InputGuard.TooLong(req.ReferralCode, 20))
                return ApiHelpers.Error("Referral code is too long.");
            var (ok, message, attemptId) = auth.SignUp(req.FullName, req.Email,
                req.PhoneNumber, req.Password, req.ConfirmPassword, req.Cnic, req.ReferralCode);
            return ok ? Results.Json(new { message, attemptId }) : ApiHelpers.ErrorWithAttempt(message, attemptId);
        });

        otpApp.MapPost("/api/auth/verify-otp", (OtpRequest req) =>
        {
            var (ok, message) = auth.VerifySignUpOtp(req.Email, req.Otp, req.AttemptId);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        // Login/DeleteAccount resend works only inside the verified
        // attempt; without it the reply is generic and no OTP is created.
        otpApp.MapPost("/api/auth/resend-otp", (ResendRequest req) =>
        {
            string purpose = req.Purpose is "Login" or "PasswordReset" or "DeleteAccount"
                ? req.Purpose : "SignUp";
            var (ok, message, attemptId) = auth.ResendOtp(req.Email, purpose, req.AttemptId);
            return ok ? Results.Json(new { message, attemptId }) : ApiHelpers.ErrorWithAttempt(message, attemptId);
        });

        // Login step 1: password -> OTP email + attempt id.
        app.MapPost("/api/auth/login", (LoginRequest req, HttpRequest request) =>
        {
            string ip = request.HttpContext.Connection.RemoteIpAddress?.ToString();
            var (ok, message, attemptId) = auth.LoginStep1(req.Email, req.Password, ip);
            return ok ? Results.Json(new { message, otpRequired = true, attemptId })
                      : ApiHelpers.ErrorWithAttempt(message, attemptId);
        });

        // Login step 2: OTP + attempt id -> session token.
        otpApp.MapPost("/api/auth/login-otp", (OtpRequest req) =>
        {
            var (ok, message, token, user) = auth.LoginStep2(req.Email, req.Otp, req.AttemptId);
            return ok ? Results.Json(new { message, token, user = ApiHelpers.PublicUser(user) })
                      : ApiHelpers.Error(message);
        });

        otpApp.MapPost("/api/auth/forgot-password", (ForgotPasswordRequest req) =>
        {
            var (ok, message, attemptId) = auth.ForgotPassword(req.Email);
            return ok ? Results.Json(new { message, attemptId }) : ApiHelpers.ErrorWithAttempt(message, attemptId);
        });

        otpApp.MapPost("/api/auth/reset-password", (ResetPasswordRequest req) =>
        {
            var (ok, message) = auth.ResetPassword(req.Email, req.Otp, req.NewPassword, req.AttemptId);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        app.MapPost("/api/auth/logout", (HttpRequest request) =>
        {
            auth.Logout(ApiHelpers.BearerToken(request));
            return Results.Json(new { message = "Logged out." });
        });

        app.MapGet("/api/auth/me", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            return user == null ? ApiHelpers.Unauthorized()
                                : Results.Json(ApiHelpers.PublicUser(user));
        });

        app.MapPost("/api/auth/change-password", (ChangePasswordRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = auth.ChangePassword(user, req.OldPassword, req.NewPassword);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        // Account deletion (Play requirement): password, then OTP bound
        // to that password check, then typed DELETE.
        otpApp.MapPost("/api/auth/delete-account/request-otp", (DeleteOtpRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message, attemptId) = auth.RequestDeleteOtp(user, req.Password);
            return ok ? Results.Json(new { message, attemptId }) : ApiHelpers.ErrorWithAttempt(message, attemptId);
        });

        app.MapPost("/api/auth/delete-account", (DeleteAccountRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = auth.DeleteAccount(user, req.Password, req.Otp,
                req.Confirm, req.AttemptId);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });
    }
}
