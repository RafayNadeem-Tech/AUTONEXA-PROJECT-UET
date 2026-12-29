using AutoNexaBackend.Data;
using AutoNexaBackend.Services;

namespace AutoNexaBackend.Controllers;

// Modules 3-4 + 6-7 buyer side: join deal, my bookings, cancel,
// receipt + payments, pay-order record, notifications.
public static class BuyerEndpoints
{
    public record JoinRequest(decimal TokenAmount);
    public record PayOrderRequest(decimal Amount, string PayOrderNumber,
        string BankName, string Branch, string PayableTo = null);
    public record CancelRequest(string BankName = null, string AccountTitle = null,
        string AccountNumber = null);

    public static void Map(WebApplication app, DatabaseHelper db, AuthService auth, DealService deals)
    {
        app.MapPost("/api/deals/{id:int}/join", (int id, JoinRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message, bookingId) = deals.JoinDeal(user, id, req.TokenAmount);
            return ok ? Results.Json(new { message, bookingId }) : ApiHelpers.Error(message);
        });

        app.MapGet("/api/my/bookings", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (page, size) = ApiHelpers.Paging(request);
            return Results.Json(db.ListBookingsForBuyer(user.UserId, page, size).Select(b => new
            {
                bookingId = b.BookingId, dealId = b.DealId, carName = b.CarName,
                bookingDate = b.BookingDate, status = b.Status,
                tokenAmount = b.TokenAmount, tokenStatus = b.TokenStatus, deliveryStage = b.DeliveryStage, proofStatus = b.ProofStatus
            }));
        });

        app.MapPost("/api/my/bookings/{id:int}/cancel", (int id, CancelRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = deals.CancelBooking(user, id, req?.BankName, req?.AccountTitle, req?.AccountNumber);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        // Refund re-request after Admin rejected the first one (M2):
        // cancelled booking + Held token + no open refund.
        app.MapPost("/api/my/bookings/{id:int}/refund-request", (int id, CancelRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (string.IsNullOrWhiteSpace(req?.BankName) ||
                string.IsNullOrWhiteSpace(req.AccountTitle) ||
                string.IsNullOrWhiteSpace(req.AccountNumber))
                return ApiHelpers.Error("Enter bank name, account title and account number.");
            string cap = InputGuard.Check((req.BankName, 80, "Bank name"),
                (req.AccountTitle, 80, "Account title"), (req.AccountNumber, 40, "Account number"));
            if (cap != null) return ApiHelpers.Error(cap);
            try
            {
                int refundId = db.ReRequestRefund(id, user.UserId,
                    req.BankName, req.AccountTitle, req.AccountNumber);
                db.Audit(user.UserId, "RefundReRequested", "Booking " + id + " refund " + refundId);
                return Results.Json(new { message =
                    "Refund request #" + refundId + " sent again. Status: Requested (not paid yet).", refundId });
            }
            catch (InvalidOperationException ex) { return ApiHelpers.Error(ex.Message); }
        });

        app.MapGet("/api/my/bookings/{id:int}/receipt", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var booking = db.GetBooking(id);
            if (booking == null) return ApiHelpers.Error("Booking not found.", 404);
            if (booking.BuyerId != user.UserId && user.Role != "Admin")
                return ApiHelpers.Forbidden("the booking owner");
            var receipt = db.GetReceiptForBooking(id);
            if (receipt == null) return ApiHelpers.Error(
                "No receipt yet. Receipt is issued only after Admin verifies payment proof. " +
                "Token status: " + booking.TokenStatus + ".", 404);
            return Results.Json(new
            {
                receiptNumber = receipt.ReceiptNumber, issuedDate = receipt.IssuedDate,
                amount = receipt.Amount, issuedTo = receipt.IssuedTo,
                paymentType = receipt.PaymentType, carName = booking.CarName,
                bookingStatus = booking.Status, tokenStatus = booking.TokenStatus,
                payments = db.ListPaymentsForBooking(id).Select(p => new
                {
                    paymentId = p.PaymentId, amount = p.Amount, paymentDate = p.PaymentDate,
                    status = p.Status, paymentType = p.PaymentType,
                    receiptNumber = p.ReceiptNumber, payOrderNumber = p.PayOrderNumber,
                    bankName = p.BankName
                })
            });
        });

        app.MapPost("/api/my/bookings/{id:int}/payorder", (int id, PayOrderRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = deals.RecordPayOrder(user, id, req.Amount,
                req.PayOrderNumber, req.BankName, req.Branch, req.PayableTo);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        app.MapGet("/api/my/notifications", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (page, size) = ApiHelpers.Paging(request);
            return Results.Json(db.ListNotifications(user.UserId, page, size).Select(n => new
            {
                notificationId = n.NotificationId, message = n.Message, type = n.Type,
                sentDate = n.SentDate, isRead = n.IsRead,
                relatedDealId = n.RelatedDealId, relatedBookingId = n.RelatedBookingId
            }));
        });

        app.MapPost("/api/my/notifications/{id:int}/read", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            db.MarkNotificationRead(id, user.UserId);
            return Results.Json(new { message = "Marked as read." });
        });

        app.MapPost("/api/my/notifications/read-all", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            db.MarkAllNotificationsRead(user.UserId);
            return Results.Json(new { message = "All notifications marked as read." });
        });
    }
}
