using AutoNexaBackend.Data;
using AutoNexaBackend.Services;

namespace AutoNexaBackend.Controllers;

// Extra real features: CNIC identity, dealer verification, refund
// requests, payment proof upload, support tickets, wishlist,
// reminders, delivery stages, inspection reports, referral, audit log,
// digital agreement document.
public static class FeatureEndpoints
{
    public record CnicRequest(string Cnic);
    public record DealerAppRequest(string ShopName, string Address, string City,
        string Phone, string DocumentNote);
    public record ReviewRequest(string Note);
    public record RefundRequestBody(string Reason);
    public record ProofRequest(int BookingId, string FileName, string ContentType, string Base64, string Purpose = "Token");
    public record TicketRequest(string Subject, string Message, string Category = "General");
    public record ReplyRequest(string Message, string Status);
    public record StageRequest(string Stage);
    public record InspectionRequest(string InspectorName, int CheckpointsPassed,
        int TotalCheckpoints, string Result, string ReportNotes, string Checklist = "");

    private static readonly string[] Stages =
        { "Booked", "PayOrder", "Allocated", "Ready", "Delivered" };

    public static void Map(WebApplication app, DatabaseHelper db, AuthService auth, DealService deals)
    {
        // ---------- Identity (CNIC) ----------
        app.MapPost("/api/my/cnic", (CnicRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = auth.SubmitCnic(user, req.Cnic);
            if (ok) db.Audit(user.UserId, "CnicSubmitted", "Masked CNIC submitted for verification");
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        app.MapPost("/api/admin/users/{id:int}/identity", (int id, ReviewRequest req, HttpRequest request) =>
        {
            // Note: req.Note carries "Verified" or "Rejected".
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var target = db.GetUserById(id);
            if (target == null) return ApiHelpers.Error("User not found.", 404);
            if (req.Note is not ("Verified" or "Rejected"))
                return ApiHelpers.Error("Review must be Verified or Rejected.");
            string status = req.Note;
            if (status == "Verified" && !db.HasSubmittedCnic(id))
                return ApiHelpers.Error("User has not submitted a CNIC yet. Cannot mark identity verified.");
            db.SetIdentityStatus(id, status);
            db.Audit(admin.UserId, "Identity" + status, "User " + id + " CNIC " + target.CnicMasked);
            db.Notify(id, status == "Verified"
                ? "Your CNIC was reviewed by Admin (format + manual review, not NADRA). You can now join group deals."
                : "Your identity verification was rejected. Please check CNIC and submit again, or contact support.",
                "Info");
            return Results.Json(new { message = "Identity marked " + status + "." });
        });

        // ---------- Dealer application ----------
        app.MapPost("/api/my/dealer-application", (DealerAppRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            // M2: the single Admin can never become a Dealer this way.
            if (user.Role == "Admin")
                return ApiHelpers.Error("Admin cannot submit a dealer application. " +
                    "The single Admin role cannot change.");
            if (string.IsNullOrWhiteSpace(req.ShopName))
                return ApiHelpers.Error("Please enter shop / dealership name.");
            string appCap = InputGuard.Check((req.ShopName, 80, "Shop name"),
                (req.Address, 200, "Address"), (req.City, 60, "City"),
                (req.Phone, 20, "Phone"), (req.DocumentNote, 500, "Document note"));
            if (appCap != null) return ApiHelpers.Error(appCap);
            if (db.CountPendingDealerApplications(user.UserId) >= 1)
                return ApiHelpers.Error("You already have a dealer application waiting for Admin review.");
            if (db.CountDealerApplicationsToday(user.UserId) >= 3)
                return ApiHelpers.Error("Dealer application limit reached for today.");
            int id;
            try
            {
                id = db.InsertDealerApplication(user.UserId, req.ShopName.Trim(),
                    req.Address ?? "", req.City ?? "", req.Phone ?? "", req.DocumentNote ?? "");
            }
            catch (InvalidOperationException ex) { return ApiHelpers.Error(ex.Message); }
            db.Audit(user.UserId, "DealerApplication", "Application " + id + " " + req.ShopName);
            return Results.Json(new { message = "Dealer application submitted. Admin will review and approve.", applicationId = id });
        });

        app.MapGet("/api/my/dealer-applications", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (page, size) = ApiHelpers.Paging(request);
            return Results.Json(db.ListDealerApplications(user.UserId, page, size).Select(PublicDealerApp));
        });

        app.MapGet("/api/admin/dealer-applications", (HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var (page, size) = ApiHelpers.Paging(request);
            request.HttpContext.Response.Headers["X-Total-Count"] =
                db.CountDealerApplications(null).ToString();
            return Results.Json(db.ListDealerApplications(null, page, size).Select(PublicDealerApp));
        });

        app.MapPost("/api/admin/dealer-applications/{id:int}/approve", (int id, ReviewRequest req, HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var application = db.GetDealerApplication(id);
            if (application == null) return ApiHelpers.Error("Application not found.", 404);
            var targetUser = db.GetUserById(application.UserId);
            if (targetUser != null && targetUser.Role == "Admin")
                return ApiHelpers.Error("Admin role cannot change. This application cannot be approved.");
            if (!db.ReviewDealerApplication(id, "Approved", req.Note))
                return ApiHelpers.Error("This application is already " + application.Status +
                    ". Only a Pending application can be approved.");
            db.SetUserRole(application.UserId, "Dealer");
            db.VerifyUserAccount(application.UserId);
            db.Audit(admin.UserId, "DealerApproved", "Application " + id + " user " + application.UserId);
            db.Notify(application.UserId,
                "Your dealer application is approved. Login again - you can now submit quotes.", "Info");
            return Results.Json(new { message = "Dealer approved. User role is now Dealer." });
        });

        app.MapPost("/api/admin/dealer-applications/{id:int}/reject", (int id, ReviewRequest req, HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var application = db.GetDealerApplication(id);
            if (application == null) return ApiHelpers.Error("Application not found.", 404);
            if (!db.ReviewDealerApplication(id, "Rejected", req.Note))
                return ApiHelpers.Error("This application is already " + application.Status +
                    ". It cannot be rejected again.");
            // Demote only when no other approved application remains.
            var target = db.GetUserById(application.UserId);
            if (target != null && target.Role == "Dealer" &&
                !db.HasApprovedDealerApplication(application.UserId))
                db.SetUserRole(application.UserId, "Buyer");
            db.Audit(admin.UserId, "DealerRejected", "Application " + id);
            db.Notify(application.UserId,
                "Your dealer application was rejected. " + (req.Note ?? "") +
                " Contact support for details.", "Info");
            return Results.Json(new { message = "Dealer application rejected." });
        });

        // ---------- Refunds ----------
        app.MapGet("/api/my/refunds", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (page, size) = ApiHelpers.Paging(request);
            return Results.Json(db.ListRefunds(user.UserId, page, size).Select(PublicRefund));
        });

        app.MapGet("/api/admin/refunds", (HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var (page, size) = ApiHelpers.Paging(request);
            request.HttpContext.Response.Headers["X-Total-Count"] = db.CountRefunds(null).ToString();
            return Results.Json(db.ListRefunds(null, page, size).Select(PublicRefund));
        });

        app.MapPost("/api/admin/refunds/{id:int}/process", (int id, ReviewRequest req, HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            string status = req.Note is "Approved" or "Paid" or "Rejected" ? req.Note : "";
            if (status == "") return ApiHelpers.Error("Next status must be Approved, Paid or Rejected.");
            try
            {
                db.ProcessRefund(id, admin.UserId, status, "Processed by Admin");
                return Results.Json(new { message = "Refund marked " + status + "." });
            }
            catch (InvalidOperationException ex) { return ApiHelpers.Error(ex.Message); }
        });

        // ---------- Payment proof upload (base64 compatibility path) ----------
        // Preferred path is multipart: POST /api/my/payment-proof/upload
        app.MapPost("/api/my/payment-proof", (ProofRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var booking = db.GetBooking(req.BookingId);
            if (booking == null) return ApiHelpers.Error("Booking not found.", 404);
            if (booking.BuyerId != user.UserId) return ApiHelpers.Forbidden("the booking owner");
            if (booking.Status == "Cancelled")
                return ApiHelpers.Error("Booking is cancelled. Proof cannot be uploaded.");
            string purpose = req.Purpose == "PayOrder" ? "PayOrder" : "Token";
            if (db.CountPendingProofs(req.BookingId) >= 5 || db.CountProofs(req.BookingId) >= 20)
                return ApiHelpers.Error("Proof limit reached for this booking (5 pending / 20 total).");
            if (db.UploadQuotaReached())
                return ApiHelpers.Error("Server upload storage is full. Contact the host admin.");
            var (paymentId, expected) = db.PendingPaymentFor(req.BookingId, purpose);
            if (paymentId == 0)
                return ApiHelpers.Error(purpose == "PayOrder"
                    ? "Record the pay order first, then upload its proof."
                    : "No pending token payment found for this booking.");
            var saved = FileStorage.SaveBase64(req.Base64, "proofs", allowPdf: true);
            if (!saved.Ok) return ApiHelpers.Error(saved.Message);
            int proofId;
            try
            {
                proofId = db.InsertPaymentProof(req.BookingId, user.UserId,
                    Path.GetFileName(req.FileName ?? "proof"), saved.ContentType,
                    saved.Size, saved.StoredName, purpose, paymentId, saved.Sha256, expected);
            }
            catch (InvalidOperationException ex)
            {
                FileStorage.DeleteStored(saved.StoredName);
                return ApiHelpers.Error(ex.Message);
            }
            db.Audit(user.UserId, "PaymentProofUploaded", "Proof " + proofId + " booking " + req.BookingId + " " + purpose);
            return Results.Json(new
            {
                message = "Payment proof uploaded. Admin will view and verify it. Money is not marked paid yet.",
                proofId
            });
        });

        app.MapGet("/api/my/payment-proofs", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (page, size) = ApiHelpers.Paging(request);
            return Results.Json(db.ListPaymentProofs(user.UserId, page, size).Select(PublicProof));
        });

        app.MapGet("/api/admin/payment-proofs", (HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var (page, size) = ApiHelpers.Paging(request);
            request.HttpContext.Response.Headers["X-Total-Count"] =
                db.CountPaymentProofs(null).ToString();
            return Results.Json(db.ListPaymentProofs(null, page, size).Select(PublicProof));
        });

        app.MapPost("/api/admin/payment-proofs/{id:int}/review", (int id, ReviewRequest req, HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            // Fail closed: only the exact word "Verified" verifies money.
            if (req.Note is not ("Verified" or "Rejected"))
                return ApiHelpers.Error("Review must be Verified or Rejected.");
            bool verified = req.Note == "Verified";
            try
            {
                string receipt = db.ReviewPaymentProof(id, admin.UserId, verified,
                    verified ? "Verified by Admin after viewing proof" : "Rejected by Admin after viewing proof");
                return Results.Json(new
                {
                    message = verified
                        ? "Proof verified. Payment completed and receipt " + receipt + " issued."
                        : "Proof rejected. No money is marked paid."
                });
            }
            catch (InvalidOperationException ex) { return ApiHelpers.Error(ex.Message); }
        });

        // ---------- Support tickets ----------
        app.MapPost("/api/my/tickets", (TicketRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (string.IsNullOrWhiteSpace(req.Subject) || string.IsNullOrWhiteSpace(req.Message))
                return ApiHelpers.Error("Please enter subject and message.");
            if (req.Subject.Length > 120 || req.Message.Length > 2000)
                return ApiHelpers.Error("Subject (120) or message (2000) is too long.");
            if (db.CountTicketsToday(user.UserId) >= 10)
                return ApiHelpers.Error("Support ticket limit reached for today (10).");
            string category = req.Category is "Payment" or "Deal" or "Account" or "Dealer" ? req.Category : "General";
            int id;
            try { id = db.InsertTicket(user.UserId, req.Subject.Trim(), req.Message.Trim(), category); }
            catch (InvalidOperationException ex) { return ApiHelpers.Error(ex.Message); }
            return Results.Json(new { message = "Support ticket created. Admin will reply here.", ticketId = id });
        });

        app.MapGet("/api/my/tickets", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (page, size) = ApiHelpers.Paging(request);
            var tickets = db.ListTickets(user.UserId, page, size);
            var replies = db.ListRepliesForTickets(tickets.Select(x => x.TicketId).ToList());
            return Results.Json(tickets.Select(t => PublicTicket(t, replies[t.TicketId])));
        });

        app.MapGet("/api/admin/tickets", (HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var (page, size) = ApiHelpers.Paging(request);
            request.HttpContext.Response.Headers["X-Total-Count"] = db.CountTickets(null).ToString();
            var tickets = db.ListTickets(null, page, size);
            var replies = db.ListRepliesForTickets(tickets.Select(x => x.TicketId).ToList());
            return Results.Json(tickets.Select(t => PublicTicket(t, replies[t.TicketId])));
        });

        app.MapPost("/api/tickets/{id:int}/reply", (int id, ReplyRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var ticket = db.GetTicket(id);
            if (ticket == null) return ApiHelpers.Error("Ticket not found.", 404);
            if (ticket.UserId != user.UserId && user.Role != "Admin")
                return ApiHelpers.Forbidden("the ticket owner or Admin");
            if (string.IsNullOrWhiteSpace(req.Message) || req.Message.Length > 2000)
                return ApiHelpers.Error("Please enter a reply message (maximum 2000 characters).");
            if (db.CountTicketRepliesToday(user.UserId) >= 50)
                return ApiHelpers.Error("Ticket reply limit reached for today (50).");
            try { db.InsertTicketReply(id, user.UserId, InputGuard.Clean(req.Message, 2000)); }
            catch (InvalidOperationException ex) { return ApiHelpers.Error(ex.Message); }
            if (user.Role == "Admin")
            {
                db.SetTicketStatus(id, req.Status == "Closed" ? "Closed" : "Answered");
                db.Notify(ticket.UserId, "Admin replied to your support ticket: " + ticket.Subject, "Info");
            }
            return Results.Json(new { message = "Reply sent." });
        });

        // ---------- Wishlist + reminders ----------
        app.MapPost("/api/my/wishlist/{dealId:int}", (int dealId, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var wishDeal = db.GetDeal(dealId);
            if (wishDeal == null) return ApiHelpers.Error("Deal not found.", 404);
            var wishCar = db.GetCar(wishDeal.VehicleId);
            if (wishCar == null || !wishCar.IsAvailable || wishCar.ApprovalStatus != "Approved")
                return ApiHelpers.Error("Deal not found.", 404);
            if (db.CountWishlist(user.UserId) >= 200)
                return ApiHelpers.Error("Wishlist limit reached (200 deals).");
            try { db.AddWishlist(user.UserId, dealId); }
            catch (InvalidOperationException ex) { return ApiHelpers.Error(ex.Message); }
            return Results.Json(new { message = "Deal saved to wishlist. You will get deadline alerts." });
        });

        app.MapDelete("/api/my/wishlist/{dealId:int}", (int dealId, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            db.RemoveWishlist(user.UserId, dealId);
            return Results.Json(new { message = "Removed from wishlist." });
        });

        app.MapGet("/api/my/wishlist", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            return Results.Json(db.ListWishlistDeals(user.UserId).Select(ApiHelpers.PublicDeal));
        });

        // Scheduler runs this automatically; Admin button is only a manual check.
        app.MapPost("/api/admin/reminders/run", (HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            int sent = db.RunReminders();
            db.Audit(admin.UserId, "RemindersRun", sent + " reminder notifications sent");
            return Results.Json(new { message = "Reminders checked. " + sent + " notification(s) sent." });
        });

        // ---------- Delivery stage ----------
        app.MapPost("/api/admin/bookings/{id:int}/delivery-stage", (int id, StageRequest req, HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var booking = db.GetBooking(id);
            if (booking == null) return ApiHelpers.Error("Booking not found.", 404);
            if (!Stages.Contains(req.Stage))
                return ApiHelpers.Error("Stage must be one of: " + string.Join(", ", Stages));
            // H5: delivery only for Confirmed bookings, one step at a
            // time. A Cancelled booking can never become Delivered.
            if (booking.Status != "Confirmed")
                return ApiHelpers.Error("Delivery stage can change only for a Confirmed booking. " +
                    "Current booking status: " + booking.Status + ".");
            int currentIdx = Array.IndexOf(Stages, booking.DeliveryStage);
            int nextIdx = Array.IndexOf(Stages, req.Stage);
            if (nextIdx < currentIdx)
                return ApiHelpers.Error("Delivery stage cannot go backward (" +
                    booking.DeliveryStage + " -> " + req.Stage + ").");
            if (nextIdx > currentIdx + 1)
                return ApiHelpers.Error("Delivery stage must move one step at a time (" +
                    booking.DeliveryStage + " -> " + Stages[currentIdx + 1] + " next).");
            db.SetDeliveryStage(id, req.Stage);
            db.Audit(admin.UserId, "DeliveryStage", "Booking " + id + " -> " + req.Stage);
            db.Notify(booking.BuyerId, "Delivery update for " + booking.CarName +
                ": stage is now " + req.Stage + ".", "DealUpdate");
            return Results.Json(new { message = "Delivery stage updated to " + req.Stage + "." });
        });

        // ---------- Inspection report ----------
        app.MapGet("/api/cars/{id:int}/inspection", (int id, HttpRequest request) =>
        {
            var car = db.GetCar(id);
            if (car == null) return ApiHelpers.Error("Car not found.", 404);
            if (car.ApprovalStatus != "Approved" || !car.IsAvailable)
            {
                var viewer = ApiHelpers.CurrentUser(request, auth);
                if (viewer == null || (viewer.Role != "Admin" && car.OwnerUserId != viewer.UserId))
                    return ApiHelpers.Error("Car not found.", 404);
            }
            var report = db.GetLatestInspection(id);
            return report == null
                ? Results.Json(new { found = false, message = "No inspection report yet for this car." })
                : Results.Json(new
                {
                    found = true, inspectionId = report.InspectionId,
                    inspectorName = report.InspectorName, inspectionDate = report.InspectionDate,
                    checkpointsPassed = report.CheckpointsPassed,
                    totalCheckpoints = report.TotalCheckpoints,
                    checklist = report.Checklist, inspectionDateText = report.InspectionDate,
                    scorePercent = report.TotalCheckpoints == 0 ? 0
                        : Math.Round(100.0 * report.CheckpointsPassed / report.TotalCheckpoints, 1),
                    result = report.Result, reportNotes = report.ReportNotes
                });
        });

        app.MapPost("/api/admin/cars/{id:int}/inspection", (int id, InspectionRequest req, HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            if (db.GetCar(id) == null) return ApiHelpers.Error("Car not found.", 404);
            if (req.TotalCheckpoints <= 0 || req.CheckpointsPassed < 0 ||
                req.CheckpointsPassed > req.TotalCheckpoints)
                return ApiHelpers.Error("Checkpoints passed must be between 0 and total checkpoints.");
            string inspCap = InputGuard.Check((req.InspectorName, 80, "Inspector name"),
                (req.ReportNotes, 2000, "Report notes"), (req.Checklist, 2000, "Checklist"));
            if (inspCap != null) return ApiHelpers.Error(inspCap);
            string result = req.Result is "Pass" or "Fail" or "Conditional" ? req.Result : "Conditional";
            db.InsertInspection(id, InputGuard.Clean(req.InspectorName, 80) is { Length: > 0 } insp ? insp : "Admin",
                req.CheckpointsPassed, req.TotalCheckpoints, result,
                InputGuard.Clean(req.ReportNotes, 2000), InputGuard.Clean(req.Checklist, 2000));
            db.Audit(admin.UserId, "InspectionAdded", "Car " + id + " " +
                req.CheckpointsPassed + "/" + req.TotalCheckpoints);
            return Results.Json(new { message = "Inspection report saved." });
        });

        // ---------- Referral ----------
        app.MapGet("/api/my/referral", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            return Results.Json(new
            {
                referralCode = user.ReferralCode,
                referredUsers = db.ReferralCount(user.UserId),
                benefitStatus = "Recorded. Admin will announce any referral benefit - no cash is promised in the app.",
                inviteText = "Join AutoNexa group car buying with my referral code " +
                    user.ReferralCode + ". Buy your car in a group and pay less."
            });
        });

        // ---------- Audit log (Admin) ----------
        app.MapGet("/api/admin/audit-log", (HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var (page, size) = ApiHelpers.Paging(request);
            return Results.Json(db.ListAudit(size, page).Select(a => new
            {
                auditId = a.AuditId, actorName = a.ActorName, action = a.Action,
                details = a.Details, createdDate = a.CreatedDate
            }));
        });

        // ---------- Digital agreement document ----------
        app.MapGet("/api/my/bookings/{id:int}/agreement", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var booking = db.GetBooking(id);
            if (booking == null) return ApiHelpers.Error("Booking not found.", 404);
            if (booking.BuyerId != user.UserId && user.Role != "Admin")
                return ApiHelpers.Forbidden("the booking owner");
            var deal = db.GetDeal(booking.DealId);
            var receipt = db.GetReceiptForBooking(id);
            string agreementId = "AGR-" + DateTime.UtcNow.Year + "-" +
                booking.BookingId.ToString("0000") + "-" +
                HashPepper.Hmac("agreement", booking.BookingId.ToString()).Substring(0, 6)
                    .Replace("+", "X").Replace("/", "Y").ToUpperInvariant();
            string text =
                "AUTONEXA GROUP CAR BUYING - DIGITAL AGREEMENT\n" +
                "Agreement ID: " + agreementId + "\n" +
                "Date: " + DateTime.UtcNow.ToString("dd MMM yyyy") + "\n\n" +
                "Buyer: " + booking.BuyerName + "\n" +
                "Car: " + booking.CarName + "\n" +
                "Market price: PKR " + (deal == null ? "-" : deal.BasePrice.ToString("N0")) + "\n" +
                "Group / locked price: PKR " + (deal == null ? "-" :
                    (deal.NegotiatedPrice ?? Math.Round(deal.BasePrice * (1 - deal.DiscountPercent / 100m))).ToString("N0")) + "\n" +
                "Agreement version: 4.0 (20 Dec 2026)\n" +
                "Token amount: PKR " + booking.TokenAmount.ToString("N0") +
                " (status: " + booking.TokenStatus + ")\n" +
                "Receipt: " + (receipt == null ? "Not issued yet (only after proof verification)" : receipt.ReceiptNumber) + "\n" +
                "Booking status: " + booking.Status + " | Delivery stage: " + booking.DeliveryStage + "\n\n" +
                "REFUND RULES\n" +
                "1. Seat reservation (TokenPending) holds no verified money. Token becomes Held only after Admin verifies payment proof.\n" +
                "1b. Held token is refundable if buyer cancels before price lock, or if Admin cancels/expires the deal.\n" +
                "2. Refund flow: Requested -> Admin Approved -> Paid to buyer bank account.\n" +
                "3. After pay order / car allocation, cancellation needs Admin approval and dealer terms apply.\n" +
                "4. Car price is paid to the dealer by pay order, never to AutoNexa personal accounts.\n\n" +
                "This digital document is generated by AutoNexa backend. " +
                "Keep it with your receipt. For a signed legal agreement, Admin and buyer sign a printed copy.";
            return Results.Json(new { agreementId, agreementText = text });
        });
    }

    private static object PublicDealerApp(DealerApplicationRow a) => new
    {
        applicationId = a.ApplicationId, userId = a.UserId, userName = a.UserName,
        email = a.Email, shopName = a.ShopName, address = a.Address, city = a.City,
        phone = a.Phone, documentNote = a.DocumentNote, status = a.Status,
        createdDate = a.CreatedDate, reviewNote = a.ReviewNote, documentCount = a.DocumentCount
    };

    private static object PublicRefund(RefundRow r) => new
    {
        refundId = r.RefundId, bookingId = r.BookingId, userName = r.UserName,
        carName = r.CarName, reason = r.Reason, status = r.Status,
        requestedDate = r.RequestedDate, processedDate = r.ProcessedDate,
        adminNote = r.AdminNote, tokenAmount = r.TokenAmount, bankName = r.BankName,
        accountTitle = r.AccountTitle, accountNumberMasked = r.AccountNumberMasked
    };

    private static object PublicProof(PaymentProofRow p) => new
    {
        proofId = p.ProofId, bookingId = p.BookingId, userName = p.UserName,
        fileName = p.FileName, contentType = p.ContentType, sizeBytes = p.SizeBytes,
        status = p.Status, uploadedDate = p.UploadedDate, adminNote = p.AdminNote,
        purpose = p.Purpose, paymentId = p.PaymentId,
        expectedAmount = p.ExpectedAmount,
        duplicateWarning = p.DuplicateCount > 0
            ? "Same file was uploaded " + (p.DuplicateCount + 1) + " times. Check carefully."
            : ""
    };

    private static object PublicTicket(TicketRow t, List<TicketReplyRow> ticketReplies) => new
    {
        ticketId = t.TicketId, userName = t.UserName, subject = t.Subject,
        message = t.Message, status = t.Status, createdDate = t.CreatedDate, category = t.Category,
        replies = ticketReplies.Select(r => new
        {
            replyId = r.ReplyId, userName = r.UserName, role = r.Role,
            message = r.Message, createdDate = r.CreatedDate
        })
    };
}
