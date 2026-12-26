using AutoNexaBackend.Data;
using AutoNexaBackend.Services;

namespace AutoNexaBackend.Controllers;

// v4 endpoints: car pictures (admin upload, public view), dealer document
// upload + Admin view, payment-proof view/download, favourite cars,
// saved searches, unread count, Admin pending payments, refund bank details.
public static class V4Endpoints
{
    public record SavedSearchRequest(string Name, string QueryText, string FiltersJson);
    public record BankDetailsRequest(string BankName, string AccountTitle, string AccountNumber);
    public record ReviewDecisionRequest(string Note, string Reason = null);

    public static void Map(WebApplication app, DatabaseHelper db, AuthService auth)
    {
        // ---------- Car pictures ----------
        app.MapGet("/api/cars/{id:int}/images", (int id, HttpRequest request) =>
        {
            var car = db.GetCar(id);
            if (car == null) return ApiHelpers.Error("Car not found.", 404);
            // Pending/rejected dealer car pictures: owner Dealer or Admin only.
            if (car.ApprovalStatus != "Approved" || !car.IsAvailable)
            {
                var viewer = ApiHelpers.CurrentUser(request, auth);
                if (viewer == null || (viewer.Role != "Admin" && car.OwnerUserId != viewer.UserId))
                    return ApiHelpers.Error("Car not found.", 404);
            }
            bool visible = car.ApprovalStatus == "Approved" && car.IsAvailable;
            return Results.Json(db.ListCarImages(id).Select(i => new
            {
                imageId = i.ImageId, vehicleId = i.VehicleId, isMain = i.IsMain,
                sortOrder = i.SortOrder,
                imageUrl = "api/cars/images/" + i.ImageId + "?size=thumb" +
                    (visible ? "" : "&" + ImageUrlSigner.SignedQuery(i.ImageId).TrimStart('?')),
                fullImageUrl = "api/cars/images/" + i.ImageId +
                    (visible ? "" : ImageUrlSigner.SignedQuery(i.ImageId))
            }));
        });

        // Picture file: approved+available cars are public catalogue.
        // Pending/rejected/hidden cars need Admin/owner login OR the
        // signed URL from their list response (M1). ?size=thumb serves
        // the max-800px thumbnail; ETag/If-None-Match answers 304.
        app.MapGet("/api/cars/images/{imageId:int}", (int imageId, HttpContext ctx) =>
        {
            var image = db.GetCarImage(imageId);
            if (image == null) return ApiHelpers.Error("Picture not found.", 404);
            var car = db.GetCar(image.VehicleId);
            bool visible = car != null && car.ApprovalStatus == "Approved" && car.IsAvailable;
            if (!visible)
            {
                var viewer = ApiHelpers.CurrentUser(ctx.Request, auth);
                bool signed = ImageUrlSigner.IsValid(imageId,
                    ctx.Request.Query["exp"], ctx.Request.Query["sig"]);
                if (!signed && (viewer == null ||
                        (viewer.Role != "Admin" && car?.OwnerUserId != viewer.UserId)))
                    return ApiHelpers.Error("Picture not found.", 404);
            }
            bool thumb = ctx.Request.Query["size"] == "thumb";
            string path = thumb ? FileStorage.ThumbPathFor(image.StoredPath) : null;
            string contentType = "image/jpeg";
            if (path == null)
            {
                path = FileStorage.ResolvePath(image.StoredPath);
                contentType = image.ContentType;
            }
            if (path == null || !File.Exists(path))
                return ApiHelpers.Error("Picture not found.", 404);
            var info = new FileInfo(path);
            string etag = "\"carimg-" + imageId + "-" + (thumb ? "thumb-" : "full-") +
                info.Length + "-" + info.LastWriteTimeUtc.Ticks + "\"";
            ctx.Response.Headers.ETag = etag;
            // Short revalidation window, never immutable: a car can be
            // hidden/rejected later, and a day-long public copy would
            // keep leaking its picture. ETag/304 still saves bandwidth.
            ctx.Response.Headers.CacheControl = visible
                ? "public, max-age=300, must-revalidate"
                : "private, max-age=60, must-revalidate";
            ctx.Response.Headers.LastModified = info.LastWriteTimeUtc.ToString("R");
            if (ApiHelpers.ETagMatches(ctx.Request, etag))
                return Results.StatusCode(StatusCodes.Status304NotModified);
            return Results.File(path, contentType);
        });

        // Admin uploads one or many pictures (multipart form, field "files").
        app.MapPost("/api/admin/cars/{id:int}/images", async (int id, HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            if (db.GetCar(id) == null) return ApiHelpers.Error("Car not found.", 404);
            if (!request.HasFormContentType)
                return ApiHelpers.Error("Upload pictures as form data (multipart).");
            var form = await request.ReadFormAsync();
            var files = form.Files.GetFiles("files");
            if (files.Count == 0) files = form.Files;
            if (files.Count == 0) return ApiHelpers.Error("Please choose at least one picture.");
            if (db.UploadQuotaReached())
                return ApiHelpers.Error("Server upload storage is full. Contact the host admin.");
            int added = 0; var errors = new List<string>();
            foreach (var file in files.Take(10))
            {
                var saved = await FileStorage.SaveFormFile(file, "car-images",
                    allowPdf: false, makeThumb: true);
                if (!saved.Ok) { errors.Add(Path.GetFileName(file.FileName) + ": " + saved.Message); continue; }
                try
                {
                    db.InsertCarImage(id, Path.GetFileName(file.FileName), saved.ContentType,
                        saved.Size, saved.StoredName, saved.Sha256);
                    added++;
                }
                catch (InvalidOperationException ex)
                {
                    FileStorage.DeleteStored(saved.StoredName);
                    errors.Add(ex.Message);
                }
            }
            db.Audit(admin.UserId, "CarPicturesUploaded", "Car " + id + " added " + added);
            return added > 0
                ? Results.Json(new { message = added + " picture(s) uploaded." +
                    (errors.Count > 0 ? " Skipped: " + string.Join(" ", errors) : ""), added })
                : ApiHelpers.Error(string.Join(" ", errors));
        }).DisableAntiforgery();

        app.MapPost("/api/admin/cars/images/{imageId:int}/main", (int imageId, HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            return db.SetMainCarImage(imageId)
                ? Results.Json(new { message = "Main picture updated." })
                : ApiHelpers.Error("Picture not found.", 404);
        });

        app.MapDelete("/api/admin/cars/images/{imageId:int}", (int imageId, HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            string stored = db.DeleteCarImage(imageId);
            if (stored == null) return ApiHelpers.Error("Picture not found.", 404);
            FileStorage.DeleteStored(stored);
            db.Audit(admin.UserId, "CarPictureDeleted", "Image " + imageId);
            return Results.Json(new { message = "Picture deleted." });
        });

        // Dealer uploads pictures to OWN cars only (pending or approved).
        app.MapPost("/api/dealer/cars/{id:int}/images", async (int id, HttpRequest request) =>
        {
            var dealer = ApiHelpers.CurrentUser(request, auth);
            if (dealer == null) return ApiHelpers.Unauthorized();
            if (dealer.Role != "Dealer") return ApiHelpers.Forbidden("Dealer");
            var car = db.GetCar(id);
            if (car == null || car.OwnerUserId != dealer.UserId)
                return ApiHelpers.Error("Car not found.", 404);
            if (!db.HasApprovedDealerApplication(dealer.UserId))
                return ApiHelpers.Error("Only an approved Dealer can upload car pictures.");
            if (db.HasLiveDealForCar(id))
                return ApiHelpers.Error("This car has a live group deal. Pictures cannot change until it ends.");
            if (db.UploadQuotaReached())
                return ApiHelpers.Error("Server upload storage is full. Contact the host admin.");
            if (!request.HasFormContentType)
                return ApiHelpers.Error("Upload pictures as form data (multipart).");
            var form = await request.ReadFormAsync();
            var files = form.Files.GetFiles("files");
            if (files.Count == 0) files = form.Files;
            if (files.Count == 0) return ApiHelpers.Error("Please choose at least one picture.");
            int added = 0; var errors = new List<string>();
            foreach (var file in files.Take(10))
            {
                var saved = await FileStorage.SaveFormFile(file, "car-images",
                    allowPdf: false, makeThumb: true);
                if (!saved.Ok) { errors.Add(Path.GetFileName(file.FileName) + ": " + saved.Message); continue; }
                try
                {
                    db.InsertCarImage(id, Path.GetFileName(file.FileName), saved.ContentType,
                        saved.Size, saved.StoredName, saved.Sha256);
                    added++;
                }
                catch (InvalidOperationException ex)
                {
                    FileStorage.DeleteStored(saved.StoredName);
                    errors.Add(ex.Message);
                }
            }
            db.Audit(dealer.UserId, "DealerCarPicturesUploaded", "Car " + id + " added " + added);
            return added > 0
                ? Results.Json(new { message = added + " picture(s) uploaded." +
                    (errors.Count > 0 ? " Skipped: " + string.Join(" ", errors) : ""), added })
                : ApiHelpers.Error(string.Join(" ", errors));
        }).DisableAntiforgery();

        app.MapPost("/api/dealer/cars/images/{imageId:int}/main", (int imageId, HttpRequest request) =>
        {
            var dealer = ApiHelpers.CurrentUser(request, auth);
            if (dealer == null) return ApiHelpers.Unauthorized();
            if (dealer.Role != "Dealer") return ApiHelpers.Forbidden("Dealer");
            var image = db.GetCarImage(imageId);
            var car = image == null ? null : db.GetCar(image.VehicleId);
            if (image == null || car == null || car.OwnerUserId != dealer.UserId)
                return ApiHelpers.Error("Picture not found.", 404);
            if (db.HasLiveDealForCar(car.VehicleId))
                return ApiHelpers.Error("This car has a live group deal. Pictures cannot change until it ends.");
            return db.SetMainCarImage(imageId)
                ? Results.Json(new { message = "Main picture updated." })
                : ApiHelpers.Error("Picture not found.", 404);
        });

        app.MapDelete("/api/dealer/cars/images/{imageId:int}", (int imageId, HttpRequest request) =>
        {
            var dealer = ApiHelpers.CurrentUser(request, auth);
            if (dealer == null) return ApiHelpers.Unauthorized();
            if (dealer.Role != "Dealer") return ApiHelpers.Forbidden("Dealer");
            var image = db.GetCarImage(imageId);
            var car = image == null ? null : db.GetCar(image.VehicleId);
            if (image == null || car == null || car.OwnerUserId != dealer.UserId)
                return ApiHelpers.Error("Picture not found.", 404);
            if (db.HasLiveDealForCar(car.VehicleId))
                return ApiHelpers.Error("This car has a live group deal. Pictures cannot change until it ends.");
            string stored = db.DeleteCarImage(imageId);
            if (stored == null) return ApiHelpers.Error("Picture not found.", 404);
            FileStorage.DeleteStored(stored);
            db.Audit(dealer.UserId, "DealerCarPictureDeleted", "Image " + imageId);
            return Results.Json(new { message = "Picture deleted." });
        });

        // ---------- Payment proof view/download (owner or Admin only) ----------
        app.MapGet("/api/payment-proofs/{id:int}/file", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var proof = db.GetPaymentProof(id);
            if (proof == null) return ApiHelpers.Error("Payment proof not found.", 404);
            if (proof.UserId != user.UserId && user.Role != "Admin")
                return ApiHelpers.Forbidden("the proof owner or Admin");
            string path = FileStorage.ResolvePath(proof.StoredPath);
            if (path == null || !File.Exists(path))
                return ApiHelpers.Error("Proof file is missing on the server.", 404);
            db.Audit(user.UserId, "PaymentProofViewed", "Proof " + id + " booking " + proof.BookingId);
            return Results.File(path, proof.ContentType, proof.FileName);
        });

        // Multipart proof upload (preferred; base64 endpoint stays for compatibility).
        app.MapPost("/api/my/payment-proof/upload", async (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (!request.HasFormContentType)
                return ApiHelpers.Error("Upload proof as form data (multipart).");
            var form = await request.ReadFormAsync();
            int.TryParse(form["bookingId"], out int bookingId);
            string purpose = form["purpose"] == "PayOrder" ? "PayOrder" : "Token";
            var booking = db.GetBooking(bookingId);
            if (booking == null) return ApiHelpers.Error("Booking not found.", 404);
            if (booking.BuyerId != user.UserId) return ApiHelpers.Forbidden("the booking owner");
            if (booking.Status == "Cancelled")
                return ApiHelpers.Error("Booking is cancelled. Proof cannot be uploaded.");
            if (db.CountPendingProofs(bookingId) >= 5 || db.CountProofs(bookingId) >= 20)
                return ApiHelpers.Error("Proof limit reached for this booking (5 pending / 20 total). " +
                    "Wait for Admin review.");
            if (db.UploadQuotaReached())
                return ApiHelpers.Error("Server upload storage is full. Contact the host admin.");
            // Bind proof to the exact pending payment + expected amount (H4).
            var (paymentId, expected) = db.PendingPaymentFor(bookingId, purpose);
            if (paymentId == 0)
                return ApiHelpers.Error(purpose == "PayOrder"
                    ? "Record the pay order first, then upload its proof."
                    : "No pending token payment found for this booking.");
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            var saved = await FileStorage.SaveFormFile(file, "proofs", allowPdf: true);
            if (!saved.Ok) return ApiHelpers.Error(saved.Message);
            int proofId;
            try
            {
                proofId = db.InsertPaymentProof(bookingId, user.UserId,
                    Path.GetFileName(file.FileName), saved.ContentType, saved.Size,
                    saved.StoredName, purpose, paymentId, saved.Sha256, expected);
            }
            catch (InvalidOperationException ex)
            {
                FileStorage.DeleteStored(saved.StoredName);
                return ApiHelpers.Error(ex.Message);
            }
            db.Audit(user.UserId, "PaymentProofUploaded", "Proof " + proofId + " booking " + bookingId + " " + purpose);
            return Results.Json(new
            {
                message = "Payment proof uploaded. Admin will view and verify it. " +
                    "Money is not marked paid until verification.",
                proofId
            });
        }).DisableAntiforgery();

        // ---------- Dealer documents ----------
        app.MapPost("/api/my/dealer-documents/upload", async (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (!request.HasFormContentType)
                return ApiHelpers.Error("Upload document as form data (multipart).");
            var form = await request.ReadFormAsync();
            int.TryParse(form["applicationId"], out int applicationId);
            // M13: documents need the user's own dealer application
            // (pending or approved). A plain Buyer cannot upload any.
            var application = applicationId > 0
                ? db.GetDealerApplication(applicationId)
                : db.ListDealerApplications(user.UserId, 1, 1).FirstOrDefault();
            if (application == null || application.UserId != user.UserId ||
                application.Status == "Rejected")
                return ApiHelpers.Error("Submit a dealer application first, then upload documents for it.", 404);
            if (db.CountDealerDocuments(user.UserId) >= 20)
                return ApiHelpers.Error("Dealer document limit reached (20). Contact Admin.");
            if (db.UploadQuotaReached())
                return ApiHelpers.Error("Server upload storage is full. Contact the host admin.");
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            var saved = await FileStorage.SaveFormFile(file, "dealer-docs", allowPdf: true);
            if (!saved.Ok) return ApiHelpers.Error(saved.Message);
            int docId;
            try
            {
                docId = db.InsertDealerDocument(
                    application.ApplicationId, user.UserId,
                    Path.GetFileName(file.FileName), saved.ContentType, saved.Size,
                    saved.StoredName, saved.Sha256);
            }
            catch (InvalidOperationException ex)
            {
                FileStorage.DeleteStored(saved.StoredName);
                return ApiHelpers.Error(ex.Message);
            }
            db.Audit(user.UserId, "DealerDocumentUploaded", "Document " + docId);
            return Results.Json(new { message = "Document uploaded. Admin will view it before approval.", documentId = docId });
        }).DisableAntiforgery();

        app.MapGet("/api/admin/dealer-documents", (HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var (page, size) = ApiHelpers.Paging(request);
            return Results.Json(db.ListDealerDocuments(null, page, size).Select(d => new
            {
                documentId = d.DocumentId, applicationId = d.ApplicationId, userId = d.UserId,
                fileName = d.FileName, contentType = d.ContentType, sizeBytes = d.SizeBytes,
                status = d.Status, uploadedDate = d.UploadedDate
            }));
        });

        app.MapGet("/api/dealer-documents/{id:int}/file", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var doc = db.GetDealerDocument(id);
            if (doc == null) return ApiHelpers.Error("Document not found.", 404);
            if (doc.UserId != user.UserId && user.Role != "Admin")
                return ApiHelpers.Forbidden("the document owner or Admin");
            string path = FileStorage.ResolvePath(doc.StoredPath);
            if (path == null || !File.Exists(path))
                return ApiHelpers.Error("Document file is missing on the server.", 404);
            db.Audit(user.UserId, "DealerDocumentViewed", "Document " + id);
            return Results.File(path, doc.ContentType, doc.FileName);
        });

        // ---------- Favourite cars + saved searches + unread ----------
        app.MapPost("/api/my/favourite-cars/{vehicleId:int}", (int vehicleId, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var favCar = db.GetCar(vehicleId);
            if (favCar == null || !favCar.IsAvailable || favCar.ApprovalStatus != "Approved")
                return ApiHelpers.Error("Car not found.", 404);
            if (db.CountFavourites(user.UserId) >= 200)
                return ApiHelpers.Error("Favourite limit reached (200 cars).");
            try { db.AddFavouriteCar(user.UserId, vehicleId); }
            catch (InvalidOperationException ex) { return ApiHelpers.Error(ex.Message); }
            return Results.Json(new { message = "Saved to favourites." });
        });
        app.MapDelete("/api/my/favourite-cars/{vehicleId:int}", (int vehicleId, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            db.RemoveFavouriteCar(user.UserId, vehicleId);
            return Results.Json(new { message = "Removed from favourites." });
        });
        app.MapGet("/api/my/favourite-cars", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            return Results.Json(db.ListFavouriteCars(user.UserId).Select(ApiHelpers.PublicCarList));
        });
        app.MapGet("/api/my/favourite-ids", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            return Results.Json(new
            {
                carIds = db.FavouriteCarIds(user.UserId),
                dealIds = db.WishlistDealIds(user.UserId)
            });
        });

        app.MapPost("/api/my/saved-searches", (SavedSearchRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length > 60)
                return ApiHelpers.Error("Please give the saved search a short name.");
            if (InputGuard.TooLong(req.QueryText, 500) || InputGuard.TooLong(req.FiltersJson, 2000))
                return ApiHelpers.Error("Saved search text is too long (query 500, filters 2000 characters).");
            if (db.CountSavedSearches(user.UserId) >= 20)
                return ApiHelpers.Error("Saved search limit reached (20). Delete an old search first.");
            int id;
            try
            {
                id = db.InsertSavedSearch(user.UserId, req.Name.Trim(),
                    req.QueryText ?? "", req.FiltersJson ?? "{}");
            }
            catch (InvalidOperationException ex) { return ApiHelpers.Error(ex.Message); }
            return Results.Json(new { message = "Search saved.", searchId = id });
        });
        app.MapGet("/api/my/saved-searches", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            return Results.Json(db.ListSavedSearches(user.UserId).Select(s => new
            {
                searchId = s.SearchId, name = s.Name, queryText = s.QueryText,
                filtersJson = s.FiltersJson, createdDate = s.CreatedDate
            }));
        });
        app.MapDelete("/api/my/saved-searches/{id:int}", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            return db.DeleteSavedSearch(id, user.UserId)
                ? Results.Json(new { message = "Saved search deleted." })
                : ApiHelpers.Error("Saved search not found.", 404);
        });

        app.MapGet("/api/my/notifications/unread-count", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            return Results.Json(new { unread = db.UnreadNotificationCount(user.UserId) });
        });

        // ---------- Admin money queue + refund bank details ----------
        app.MapGet("/api/admin/pending-payments", (HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var (page, size) = ApiHelpers.Paging(request);
            return Results.Json(db.ListPendingPayments(page, size).Select(p => new
            {
                paymentId = p.PaymentId, bookingId = p.BookingId, amount = p.Amount,
                status = p.Status, paymentType = p.PaymentType,
                payOrderNumber = p.PayOrderNumber, bankName = p.BankName
            }));
        });

        app.MapPost("/api/my/refunds/{id:int}/bank-details", (int id, BankDetailsRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (string.IsNullOrWhiteSpace(req.BankName) ||
                string.IsNullOrWhiteSpace(req.AccountTitle) ||
                string.IsNullOrWhiteSpace(req.AccountNumber))
                return ApiHelpers.Error("Enter bank name, account title and account number.");
            string bankCap = InputGuard.Check((req.BankName, 80, "Bank name"),
                (req.AccountTitle, 80, "Account title"), (req.AccountNumber, 40, "Account number"));
            if (bankCap != null) return ApiHelpers.Error(bankCap);
            return db.SetRefundBankDetails(id, user.UserId, req.BankName.Trim(),
                    req.AccountTitle.Trim(), req.AccountNumber.Trim())
                ? Results.Json(new { message = "Bank details saved for refund." })
                : ApiHelpers.Error("Refund not found or already closed.", 404);
        });

        // Admin sees full refund account only here (never in buyer list).
        app.MapGet("/api/admin/refunds/{id:int}/account", (int id, HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var refund = db.GetRefund(id);
            if (refund == null) return ApiHelpers.Error("Refund not found.", 404);
            db.Audit(admin.UserId, "RefundAccountViewed", "Refund " + id + " bank account viewed");
            return Results.Json(new
            {
                refundId = id, bankName = refund.BankName,
                accountTitle = refund.AccountTitle,
                accountNumber = db.RefundAccountForAdmin(id)
            });
        });

        // ---------- Cancellation requests (after price lock, H5) ----------
        app.MapGet("/api/admin/cancellation-requests", (HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var (page, size) = ApiHelpers.Paging(request);
            request.HttpContext.Response.Headers["X-Total-Count"] =
                db.CountCancellationRequests().ToString();
            return Results.Json(db.ListCancellationRequests(page, size).Select(r => new
            {
                requestId = r.RequestId, bookingId = r.BookingId, userName = r.UserName,
                carName = r.CarName, reason = r.Reason, status = r.Status,
                createdDate = r.CreatedDate, reviewNote = r.ReviewNote
            }));
        });

        app.MapPost("/api/admin/cancellation-requests/{id:int}/review",
            (int id, ReviewDecisionRequest req, HttpRequest request) =>
        {
            var admin = ApiHelpers.CurrentUser(request, auth);
            if (admin == null) return ApiHelpers.Unauthorized();
            if (admin.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            if (req.Note is not ("Approved" or "Rejected"))
                return ApiHelpers.Error("Review must be Approved or Rejected.");
            try
            {
                db.ReviewCancellationRequest(id, admin.UserId,
                    req.Note == "Approved", req.Reason);
                return Results.Json(new { message =
                    "Cancellation request " + req.Note.ToLowerInvariant() + "." });
            }
            catch (InvalidOperationException ex) { return ApiHelpers.Error(ex.Message); }
        }).DisableAntiforgery();
    }
}
