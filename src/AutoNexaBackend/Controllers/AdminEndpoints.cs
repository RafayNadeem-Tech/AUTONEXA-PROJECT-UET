using AutoNexaBackend.Data;
using AutoNexaBackend.Services;

namespace AutoNexaBackend.Controllers;

// Module 8 + Module 5 admin side. Every endpoint checks Admin on the
// server. There is only one Admin; roles can only become Buyer/Dealer.
public static class AdminEndpoints
{
    public record CarRequest(string Make, string Model, string Variant, int Year,
        decimal BasePrice, string Colour, string VehicleType, string Transmission,
        int EngineCapacityCc, string FuelType, int Seats,
        decimal GroupDiscountPercent = 0, int EstimatedDeliveryDays = 60,
        int MileageKm = 0, string Condition = "", string City = "",
        string PriceSource = "", string PriceDate = "", string Features = "",
        string ConditionNotes = "");
    public record CarPriceRequest(decimal BasePrice);
    public record DealRequest(int VehicleId, int TargetGroupSize, string DeadlineDate,
        decimal DiscountPercent);
    public record RoleRequest(string Role);
    public record ReviewBody(string Note = null);

    public static void Map(WebApplication app, DatabaseHelper db, AuthService auth, DealService deals)
    {
        app.MapGet("/api/admin/stats", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var s = db.GetStats();
            var counts = db.AdminCounts();
            return Results.Json(new
            {
                totalUsers = s.TotalUsers, liveDeals = s.LiveDeals,
                totalBookings = s.TotalBookings, tokensHeld = s.TokensHeld,
                commissionEstimate = s.CommissionEstimate,
                tokensPending = counts.TokensPending,
                pendingProofs = counts.PendingProofs,
                pendingRefunds = counts.PendingRefunds,
                openTickets = counts.OpenTickets,
                smtpConfigured = auth.SmtpConfigured
            });
        });

        app.MapPost("/api/admin/test-email", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = auth.SendTestEmail(user);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        app.MapGet("/api/admin/users", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var (page, size) = ApiHelpers.Paging(request);
            string identity = request.Query["identity"];
            request.HttpContext.Response.Headers["X-Total-Count"] =
                db.CountUsers(identity).ToString();
            return Results.Json(db.ListUsers(page, size, request.Query["search"], identity)
                .Select(ApiHelpers.PublicUser));
        });


        // One-click Excel export: all user data as CSV (opens in Excel).
        app.MapGet("/api/admin/users/export.csv", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("UserId,FullName,Email,Phone,Role,EmailVerified,Active,CNIC,IdentityStatus");
            string Esc(string v) => "\"" + (v ?? "").Replace("\"", "\"\"") + "\"";
            for (int page = 1; ; page++)
            {
                var rows = db.ListUsers(page, 50, "", "");
                if (rows.Count == 0) break;
                foreach (var u in rows)
                    sb.AppendLine(string.Join(",", u.UserId, Esc(u.FullName), Esc(u.Email),
                        Esc(u.PhoneNumber), Esc(u.Role), u.IsEmailVerified, u.IsActive,
                        Esc(u.CnicMasked), Esc(u.IdentityStatus)));
                if (rows.Count < 50) break;
            }
            db.Audit(user.UserId, "UsersExported", "Admin exported all users to Excel CSV");
            return Results.File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()),
                "text/csv", "AutoNexa_Users.csv");
        });

        app.MapPost("/api/admin/users/{id:int}/verify", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = deals.AdminVerifyUser(user, id);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        app.MapPost("/api/admin/users/{id:int}/deactivate", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = deals.AdminSetUserActive(user, id, false);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        app.MapPost("/api/admin/users/{id:int}/activate", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = deals.AdminSetUserActive(user, id, true);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        // Promote Buyer -> Dealer (or back). "Admin" is always refused.
        app.MapPost("/api/admin/users/{id:int}/role", (int id, RoleRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = deals.AdminSetUserRole(user, id, req.Role);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        // Admin catalogue includes hidden cars so Admin can show them again.
        app.MapGet("/api/admin/cars", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var (page, size) = ApiHelpers.Paging(request);
            var cars = db.ListCars(request.Query["search"], request.Query["type"],
                null, null, null, null, null, null, null, null, page, size, true);
            return Results.Json(cars.Select(c => ApiHelpers.PublicCar(c, includeOwner: true)));
        });

        app.MapGet("/api/admin/cars/{id:int}", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var car = db.GetCar(id);
            return car == null ? ApiHelpers.Error("Car not found.", 404)
                               : Results.Json(ApiHelpers.PublicCar(car, includeOwner: true));
        });

        app.MapPost("/api/admin/cars", (CarRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message, carId) = deals.AddCar(user, req.Make, req.Model, req.Year,
                req.BasePrice, req.Colour, req.VehicleType, req.Variant,
                req.Transmission, req.EngineCapacityCc, req.FuelType, req.Seats,
                req.GroupDiscountPercent, req.EstimatedDeliveryDays, req.MileageKm,
                req.Condition, req.City, req.PriceSource, req.PriceDate,
                req.Features, req.ConditionNotes);
            return ok ? Results.Json(new { message, carId }) : ApiHelpers.Error(message);
        });

        app.MapPost("/api/admin/cars/{id:int}/price", (int id, CarPriceRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            if (db.GetCar(id) == null) return ApiHelpers.Error("Car not found.", 404);
            if (req.BasePrice <= 0 || req.BasePrice != Math.Floor(req.BasePrice) ||
                req.BasePrice > 1_000_000_000m)
                return ApiHelpers.Error("Price must be whole rupees greater than zero.");
            // Deal prices are snapshotted, so this never reprices a live
            // deal; the audit note makes the change traceable (H3).
            db.UpdateCarPrice(id, req.BasePrice);
            db.Audit(user.UserId, "CarPriceChanged", "Car " + id + " -> PKR " + req.BasePrice);
            return Results.Json(new { message = "Car price updated." });
        });

        app.MapPut("/api/admin/cars/{id:int}", (int id, CarRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            if (db.GetCar(id) == null) return ApiHelpers.Error("Car not found.", 404);
            string error = DealService.ValidateCar(req.Make, req.Model, req.Year,
                req.BasePrice, req.GroupDiscountPercent, req.Seats, req.EngineCapacityCc);
            if (error != null) return ApiHelpers.Error(error);
            db.UpdateCar(id, req.Make.Trim(), req.Model.Trim(), req.Year, req.BasePrice,
                (req.Colour ?? "").Trim(), req.VehicleType == "Used" ? "Used" : "New",
                (req.Variant ?? "").Trim(), req.Transmission ?? "Automatic",
                req.EngineCapacityCc, req.GroupDiscountPercent, req.EstimatedDeliveryDays,
                req.MileageKm, req.Condition ?? "", req.VehicleType == "Used" ? "Pending" : "",
                req.FuelType ?? "Petrol", req.Seats, req.City, req.PriceSource,
                req.PriceDate, req.Features, req.ConditionNotes);
            db.Audit(user.UserId, "CarEdited", "Car " + id);
            return Results.Json(new { message = "Car updated." });
        });

        app.MapPost("/api/admin/cars/{id:int}/deactivate", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            if (db.GetCar(id) == null) return ApiHelpers.Error("Car not found.", 404);
            if (db.HasLiveDealForCar(id))
                return ApiHelpers.Error("This car has a live group deal. " +
                    "Cancel/close the deal first, then hide the car.");
            db.SetCarAvailable(id, false);
            db.Audit(user.UserId, "CarDeactivated", "Car " + id);
            return Results.Json(new { message = "Car hidden from catalogue." });
        });

        app.MapPost("/api/admin/cars/{id:int}/activate", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var car = db.GetCar(id);
            if (car == null) return ApiHelpers.Error("Car not found.", 404);
            if (car.ApprovalStatus != "Approved")
                return ApiHelpers.Error("Approve this dealer car first, then it becomes visible.");
            db.SetCarAvailable(id, true);
            db.Audit(user.UserId, "CarActivated", "Car " + id);
            return Results.Json(new { message = "Car is visible again." });
        });

        // Approve/reject dealer-submitted cars.
        app.MapPost("/api/admin/cars/{id:int}/approve", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var car = db.GetCar(id);
            if (car == null) return ApiHelpers.Error("Car not found.", 404);
            db.SetCarApproval(id, "Approved", true);
            db.Audit(user.UserId, "CarApproved", "Car " + id);
            if (car.OwnerUserId.HasValue)
                db.Notify(car.OwnerUserId.Value,
                    "Your car " + car.Make + " " + car.Model + " was approved and is now visible.", "Success");
            return Results.Json(new { message = "Car approved and visible." });
        });

        app.MapPost("/api/admin/cars/{id:int}/reject", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var car = db.GetCar(id);
            if (car == null) return ApiHelpers.Error("Car not found.", 404);
            if (db.HasLiveDealForCar(id))
                return ApiHelpers.Error("This car has a live group deal. " +
                    "Cancel/close the deal first, then reject the car.");
            db.SetCarApproval(id, "Rejected", false);
            db.Audit(user.UserId, "CarRejected", "Car " + id);
            if (car.OwnerUserId.HasValue)
                db.Notify(car.OwnerUserId.Value,
                    "Your car " + car.Make + " " + car.Model + " was not approved. Edit details/pictures and submit again.", "Warning");
            return Results.Json(new { message = "Car rejected and hidden." });
        });

        app.MapPost("/api/admin/deals", (DealRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message, dealId) = deals.CreateDeal(user, req.VehicleId,
                req.TargetGroupSize, req.DeadlineDate, req.DiscountPercent);
            return ok ? Results.Json(new { message, dealId }) : ApiHelpers.Error(message);
        });

        app.MapPost("/api/admin/deals/{id:int}/close", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = deals.CloseDeal(user, id);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        app.MapPost("/api/admin/deals/{id:int}/cancel", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = deals.CancelDeal(user, id);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        app.MapPost("/api/admin/quotes/{id:int}/accept", (int id, ReviewBody req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = deals.AcceptQuote(user, id, req?.Note);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        app.MapGet("/api/admin/bookings", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Admin") return ApiHelpers.Forbidden("Admin");
            var (page, size) = ApiHelpers.Paging(request);
            return Results.Json(db.ListAllBookings(page, size, request.Query["status"]).Select(b => new
            {
                bookingId = b.BookingId, buyerName = b.BuyerName, dealId = b.DealId,
                carName = b.CarName, bookingDate = b.BookingDate, status = b.Status,
                tokenAmount = b.TokenAmount, tokenStatus = b.TokenStatus, deliveryStage = b.DeliveryStage
            }));
        });

        // Admin confirms a join directly (proof upload removed for now).
        app.MapPost("/api/admin/bookings/{id:int}/confirm-join", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = deals.AdminConfirmJoin(user, id);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });

        app.MapPost("/api/admin/bookings/{id:int}/cancel", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message) = deals.AdminCancelBooking(user, id);
            return ok ? Results.Json(new { message }) : ApiHelpers.Error(message);
        });
    }
}
