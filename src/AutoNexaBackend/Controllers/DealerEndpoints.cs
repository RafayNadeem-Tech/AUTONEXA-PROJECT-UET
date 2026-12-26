using AutoNexaBackend.Data;
using AutoNexaBackend.Services;

namespace AutoNexaBackend.Controllers;

// Module 5: dealer quote submit / edit / withdraw + masked bookings.
public static class DealerEndpoints
{
    public record QuoteRequest(int DealId, decimal QuotedPrice, int DeliveryDays, string Notes);
    public record CarRequest(string Make, string Model, string Variant, int Year,
        decimal BasePrice, string Colour, string VehicleType, string Transmission,
        int EngineCapacityCc, string FuelType, int Seats,
        decimal GroupDiscountPercent = 0, int EstimatedDeliveryDays = 60,
        int MileageKm = 0, string Condition = "", string City = "",
        string PriceSource = "", string PriceDate = "", string Features = "",
        string ConditionNotes = "");

    public static void Map(WebApplication app, DatabaseHelper db, AuthService auth, DealService deals)
    {
        app.MapPost("/api/dealer/quotes", (QuoteRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            var (ok, message, quoteId) = deals.SubmitQuote(user, req.DealId,
                req.QuotedPrice, req.DeliveryDays, req.Notes);
            return ok ? Results.Json(new { message, quoteId }) : ApiHelpers.Error(message);
        });

        app.MapPut("/api/dealer/quotes/{id:int}", (int id, QuoteRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Dealer") return ApiHelpers.Forbidden("Dealer");
            var quote = db.GetQuote(id);
            if (quote == null || quote.DealerId != user.UserId)
                return ApiHelpers.Error("Quote not found.", 404);
            var deal = db.GetDeal(quote.DealId);
            if (deal == null || deal.Status is "Cancelled" or "Closed" or "PriceLocked")
                return ApiHelpers.Error("This deal is closed for quote changes.");
            if (req.QuotedPrice <= 0 || req.QuotedPrice >= deal.BasePrice ||
                req.QuotedPrice != Math.Floor(req.QuotedPrice) ||
                req.QuotedPrice < Math.Ceiling(deal.BasePrice / 2m))
                return ApiHelpers.Error("Quoted price must be whole rupees below market price, " +
                    "with maximum 50% group discount.");
            if (InputGuard.TooLong(req.Notes, 500))
                return ApiHelpers.Error("Quote notes are too long (maximum 500 characters).");
            if (req.DeliveryDays < 1 || req.DeliveryDays > 365)
                return ApiHelpers.Error("Delivery days must be between 1 and 365.");
            decimal discount = Math.Round((deal.BasePrice - req.QuotedPrice) / deal.BasePrice * 100m, 2);
            bool ok = db.UpdateQuote(id, user.UserId, req.QuotedPrice, discount,
                req.DeliveryDays, req.Notes, DateTime.UtcNow.AddDays(10).ToString("yyyy-MM-dd"));
            if (ok) db.Audit(user.UserId, "QuoteEdited", "Quote " + id);
            return ok ? Results.Json(new { message = "Quote updated. Valid 10 more days." })
                      : ApiHelpers.Error("Quote is no longer pending.");
        });

        app.MapPost("/api/dealer/quotes/{id:int}/withdraw", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Dealer") return ApiHelpers.Forbidden("Dealer");
            bool ok = db.WithdrawQuote(id, user.UserId);
            if (ok) db.Audit(user.UserId, "QuoteWithdrawn", "Quote " + id);
            return ok ? Results.Json(new { message = "Quote withdrawn." })
                      : ApiHelpers.Error("Quote not found or no longer pending.", 404);
        });

        // ---------- Dealer cars: own cars only, Admin approval gate ----------
        app.MapGet("/api/dealer/cars", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Dealer") return ApiHelpers.Forbidden("Dealer");
            var (page, size) = ApiHelpers.Paging(request);
            return Results.Json(db.ListDealerCars(user.UserId, page, size)
                .Select(c => ApiHelpers.PublicCar(c, includeOwner: true)));
        });

        app.MapGet("/api/dealer/cars/{id:int}", (int id, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Dealer") return ApiHelpers.Forbidden("Dealer");
            var car = db.GetCar(id);
            return car == null || car.OwnerUserId != user.UserId
                ? ApiHelpers.Error("Car not found.", 404)
                : Results.Json(ApiHelpers.PublicCar(car, includeOwner: true));
        });

        app.MapPost("/api/dealer/cars", (CarRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Dealer") return ApiHelpers.Forbidden("Dealer");
            var (ok, message, carId) = deals.DealerAddCar(user, req.Make, req.Model,
                req.Year, req.BasePrice, req.Colour, req.VehicleType, req.Variant,
                req.Transmission, req.EngineCapacityCc, req.FuelType, req.Seats,
                req.GroupDiscountPercent, req.EstimatedDeliveryDays, req.MileageKm,
                req.Condition, req.City, req.PriceSource, req.PriceDate,
                req.Features, req.ConditionNotes);
            return ok ? Results.Json(new { message, carId }) : ApiHelpers.Error(message);
        });

        // Editing an approved dealer car sends it back to Pending/hidden,
        // so price/details cannot change after Admin approval unnoticed.
        app.MapPut("/api/dealer/cars/{id:int}", (int id, CarRequest req, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Dealer") return ApiHelpers.Forbidden("Dealer");
            var car = db.GetCar(id);
            if (car == null || car.OwnerUserId != user.UserId)
                return ApiHelpers.Error("Car not found.", 404);
            // H3: a car with a live deal cannot be edited/repriced.
            if (db.HasLiveDealForCar(id))
                return ApiHelpers.Error("This car has a live group deal. " +
                    "It cannot be edited until the deal closes or is cancelled by Admin.");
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
            db.SetCarApproval(id, "Pending", false);
            db.Audit(user.UserId, "DealerCarEdited", "Car " + id + " back to Pending");
            return Results.Json(new { message =
                "Car updated and sent for Admin approval again. It stays hidden until approved." });
        });

        // Masked: first name + stage only, no phone/CNIC.
        app.MapGet("/api/dealer/bookings", (HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role != "Dealer") return ApiHelpers.Forbidden("Dealer");
            var (page, size) = ApiHelpers.Paging(request);
            return Results.Json(db.DealerBookings(user.UserId, page, size).Select(b => new
            {
                bookingId = b.BookingId, buyerFirstName = b.BuyerFirstName,
                carName = b.CarName, status = b.Status,
                tokenStatus = b.TokenStatus, deliveryStage = b.DeliveryStage
            }));
        });
    }
}
