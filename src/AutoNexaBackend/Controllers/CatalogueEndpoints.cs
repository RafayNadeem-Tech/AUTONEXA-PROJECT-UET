using AutoNexaBackend.Data;
using AutoNexaBackend.Services;

namespace AutoNexaBackend.Controllers;

// Cars/deals are public catalogue; quotes need Dealer or Admin login.
// Health reveals NOTHING about setup, Admin or SMTP.
// Lists are slim DTOs with thumbnail URLs, ETag/304, and isFavourite /
// isWishlisted baked in for logged-in users (no extra ids request).
public static class CatalogueEndpoints
{
    public static void Map(WebApplication app, DatabaseHelper db, AuthService auth)
    {
        app.MapGet("/api/health", () => Results.Json(new { status = "OK" }));

        app.MapGet("/api/cars", (HttpRequest request, string search, string type,
            string make, string fuel, string transmission, decimal? minPrice,
            decimal? maxPrice, int? minYear, int? maxYear, string sort) =>
        {
            var (page, size) = ApiHelpers.Paging(request);
            var viewer = ApiHelpers.CurrentUser(request, auth);
            var cars = db.ListCars(search, type, make, fuel, transmission,
                minPrice, maxPrice, minYear, maxYear, sort, page, size,
                favUserId: viewer?.UserId ?? 0);
            request.HttpContext.Response.Headers["X-Total-Count"] =
                db.CountCars(search, type).ToString();
            string etag = ApiHelpers.MakeETag("cars:" + page + ":" + size + ":" +
                string.Join(",", cars.Select(c => c.VehicleId + "-" + c.BasePrice +
                    "-" + c.MainImageId + "-" + (c.IsFavourite ? 1 : 0))));
            request.HttpContext.Response.Headers.ETag = etag;
            request.HttpContext.Response.Headers.CacheControl = "private, max-age=60";
            if (ApiHelpers.ETagMatches(request, etag))
                return Results.StatusCode(StatusCodes.Status304NotModified);
            return Results.Json(cars.Select(ApiHelpers.PublicCarList));
        });

        app.MapGet("/api/cars/{id:int}", (int id, HttpRequest request) =>
        {
            var viewer = ApiHelpers.CurrentUser(request, auth);
            var car = db.GetCar(id, viewer?.UserId ?? 0);
            return car == null || !car.IsAvailable || car.ApprovalStatus != "Approved"
                ? ApiHelpers.Error("Car not found.", 404)
                : Results.Json(ApiHelpers.PublicCar(car));
        });

        // Deals for one car (P-Med-4): detail/compare no longer download
        // 50 deals to find one car's deal.
        app.MapGet("/api/cars/{id:int}/deals", (int id, HttpRequest request) =>
        {
            var car = db.GetCar(id);
            if (car == null || !car.IsAvailable || car.ApprovalStatus != "Approved")
                return ApiHelpers.Error("Car not found.", 404);
            var (page, size) = ApiHelpers.Paging(request);
            var viewer = ApiHelpers.CurrentUser(request, auth);
            return Results.Json(db.ListDealsForCar(id, page, size, viewer?.UserId ?? 0)
                .Select(ApiHelpers.PublicDeal));
        });

        app.MapGet("/api/deals", (HttpRequest request, string search, string sort,
            int? vehicleId) =>
        {
            var (page, size) = ApiHelpers.Paging(request);
            var viewer = ApiHelpers.CurrentUser(request, auth);
            var deals = vehicleId.HasValue
                ? db.ListDealsForCar(vehicleId.Value, page, size, viewer?.UserId ?? 0)
                : db.ListDeals(search, sort, page, size, viewer?.UserId ?? 0);
            request.HttpContext.Response.Headers["X-Total-Count"] =
                db.CountDeals(search).ToString();
            string etag = ApiHelpers.MakeETag("deals:" + page + ":" + size + ":" +
                string.Join(",", deals.Select(d => d.DealId + "-" + d.BasePrice + "-" +
                    d.JoinedCount + "-" + d.Status + "-" + (d.IsWishlisted ? 1 : 0))));
            request.HttpContext.Response.Headers.ETag = etag;
            request.HttpContext.Response.Headers.CacheControl = "private, max-age=60";
            if (ApiHelpers.ETagMatches(request, etag))
                return Results.StatusCode(StatusCodes.Status304NotModified);
            return Results.Json(deals.Select(ApiHelpers.PublicDeal));
        });

        app.MapGet("/api/deals/{id:int}", (int id, HttpRequest request) =>
        {
            var viewer = ApiHelpers.CurrentUser(request, auth);
            var deal = db.GetDeal(id, viewer?.UserId ?? 0);
            // A deal whose car is hidden/pending is not public either (H3),
            // unless the viewer is Admin or the owning dealer.
            if (deal != null)
            {
                var car = db.GetCar(deal.VehicleId);
                bool visible = car != null && car.IsAvailable && car.ApprovalStatus == "Approved";
                bool privileged = viewer != null && (viewer.Role == "Admin" ||
                    (car != null && car.OwnerUserId == viewer.UserId) ||
                    db.HasActiveBooking(viewer.UserId, deal.DealId));
                if (!visible && !privileged) deal = null;
            }
            return deal == null ? ApiHelpers.Error("Deal not found.", 404)
                                : Results.Json(ApiHelpers.PublicDeal(deal));
        });

        app.MapGet("/api/quotes", (int? dealId, HttpRequest request) =>
        {
            var user = ApiHelpers.CurrentUser(request, auth);
            if (user == null) return ApiHelpers.Unauthorized();
            if (user.Role is not ("Dealer" or "Admin")) return ApiHelpers.Forbidden("Dealer or Admin");
            var (page, size) = ApiHelpers.Paging(request);
            var quotes = db.ListQuotes(dealId, page, size);
            if (user.Role == "Dealer")
                quotes = quotes.Where(q => q.DealerId == user.UserId).ToList();
            request.HttpContext.Response.Headers["X-Total-Count"] =
                db.CountQuotes(dealId).ToString();
            return Results.Json(quotes.Select(ApiHelpers.PublicQuote));
        });
    }
}
