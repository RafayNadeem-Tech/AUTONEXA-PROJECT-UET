using AutoNexaBackend.Data;
using AutoNexaBackend.Services;

namespace AutoNexaBackend.Controllers;

// Shared helpers: who is logged in (Bearer session token), role errors,
// and one consistent error shape { error: "message" }.
public static class ApiHelpers
{
    public static UserRow CurrentUser(HttpRequest request, AuthService auth)
    {
        string header = request.Headers.Authorization.FirstOrDefault();
        if (header == null || !header.StartsWith("Bearer ")) return null;
        return auth.UserFromToken(header["Bearer ".Length..].Trim());
    }

    public static string BearerToken(HttpRequest request)
    {
        string header = request.Headers.Authorization.FirstOrDefault();
        return header != null && header.StartsWith("Bearer ")
            ? header["Bearer ".Length..].Trim() : null;
    }

    public static IResult Error(string message, int status = 400)
        => Results.Json(new { error = message }, statusCode: status);

    // Email-send failure still returns the attempt id, so the app can
    // offer Resend inside the same password-verified attempt (H1).
    public static IResult ErrorWithAttempt(string message, string attemptId)
        => string.IsNullOrWhiteSpace(attemptId)
            ? Error(message)
            : Results.Json(new { error = message, attemptId }, statusCode: 400);

    public static IResult Unauthorized() => Error("Please login first.", 401);
    public static IResult Forbidden(string role)
        => Error("Access denied. This part is for " + role + " only.", 403);

    public static object PublicUser(UserRow u) => new
    {
        userId = u.UserId, fullName = u.FullName, email = u.Email,
        phoneNumber = u.PhoneNumber, role = u.Role,
        isEmailVerified = u.IsEmailVerified, isActive = u.IsActive,
        cnicMasked = u.CnicMasked, identityStatus = u.IdentityStatus,
        referralCode = u.ReferralCode
    };

    public static (int Page, int PageSize) Paging(HttpRequest request)
    {
        int.TryParse(request.Query["page"], out int page);
        int.TryParse(request.Query["pageSize"], out int size);
        return (Math.Max(1, page), size <= 0 ? 20 : Math.Clamp(size, 1, 50));
    }

    // Catalogue ETag/304 support (P-Low-3): hash of the visible page
    // identity + prices, so unchanged lists answer 304 with no body.
    public static bool ETagMatches(HttpRequest request, string etag)
    {
        string header = request.Headers.IfNoneMatch.FirstOrDefault();
        return header != null && header.Split(',').Select(h => h.Trim())
            .Any(h => h == etag || h == "W/" + etag || h == "*");
    }
    public static string MakeETag(string seed)
        => "\"" + Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(seed))).Substring(0, 24).ToLowerInvariant() + "\"";

    public static string SavingLabel(decimal basePrice, decimal groupPrice)
    {
        if (basePrice <= 0) return "";
        decimal pct = (basePrice - groupPrice) / basePrice * 100m;
        if (pct < 0) return "Above market price";
        if (pct >= 10) return "Strong group saving";
        if (pct >= 5) return "Good group saving";
        if (pct > 0) return "Small group saving";
        return "No saving yet";
    }

    // List cards get the THUMBNAIL url (max 800px) + slim fields only
    // (P-High-2/P-Med-5). Detail/admin/dealer responses keep full fields.
    // Owner id/name are shown only to Admin/owning Dealer (L2), and a
    // pending car's picture URL is signed so sequential ids cannot be
    // guessed by the public (M1).
    private static string ThumbUrl(CarRow c)
    {
        if (c.MainImageId <= 0) return "";
        string url = "api/cars/images/" + c.MainImageId + "?size=thumb";
        return c.ApprovalStatus == "Approved" && c.IsAvailable
            ? url : url + "&" + Services.ImageUrlSigner.SignedQuery(c.MainImageId).TrimStart('?');
    }
    private static string FullUrl(CarRow c)
    {
        if (c.MainImageId <= 0) return "";
        string url = "api/cars/images/" + c.MainImageId;
        return c.ApprovalStatus == "Approved" && c.IsAvailable
            ? url : url + Services.ImageUrlSigner.SignedQuery(c.MainImageId);
    }

    public static object PublicCar(CarRow c, bool includeOwner = false) => new
    {
        vehicleId = c.VehicleId, make = c.Make, model = c.Model, variant = c.Variant,
        year = c.Year, basePrice = c.BasePrice, colour = c.Colour,
        isAvailable = c.IsAvailable, vehicleType = c.VehicleType,
        transmission = c.Transmission, engineCapacityCc = c.EngineCapacityCc,
        fuelType = c.FuelType, seats = c.Seats,
        groupDiscountPercent = c.GroupDiscountPercent,
        estimatedDeliveryDays = c.EstimatedDeliveryDays,
        mileageKm = c.MileageKm, condition = c.Condition,
        inspectionStatus = c.InspectionStatus,
        city = c.City, priceSource = c.PriceSource, priceDate = c.PriceDate,
        features = c.Features, conditionNotes = c.ConditionNotes,
        mainImageId = c.MainImageId,
        ownerUserId = includeOwner ? c.OwnerUserId : null,
        approvalStatus = c.ApprovalStatus,
        ownerName = includeOwner ? c.OwnerName : "",
        isFavourite = c.IsFavourite,
        imageUrl = ThumbUrl(c), fullImageUrl = FullUrl(c),
        groupPrice = Math.Round(c.BasePrice * (1 - c.GroupDiscountPercent / 100m)),
        saving = c.BasePrice - Math.Round(c.BasePrice * (1 - c.GroupDiscountPercent / 100m)),
        savingLabel = SavingLabel(c.BasePrice,
            Math.Round(c.BasePrice * (1 - c.GroupDiscountPercent / 100m)))
    };

    // Slim list DTO: only what Cars list cards bind (P-Med-5).
    public static object PublicCarList(CarRow c) => new
    {
        vehicleId = c.VehicleId, make = c.Make, model = c.Model, variant = c.Variant,
        year = c.Year, basePrice = c.BasePrice, colour = c.Colour,
        isAvailable = c.IsAvailable, vehicleType = c.VehicleType,
        transmission = c.Transmission, engineCapacityCc = c.EngineCapacityCc,
        fuelType = c.FuelType, seats = c.Seats,
        groupDiscountPercent = c.GroupDiscountPercent,
        estimatedDeliveryDays = c.EstimatedDeliveryDays,
        mileageKm = c.MileageKm, condition = c.Condition, city = c.City,
        mainImageId = c.MainImageId, approvalStatus = c.ApprovalStatus,
        isFavourite = c.IsFavourite, imageUrl = ThumbUrl(c),
        groupPrice = Math.Round(c.BasePrice * (1 - c.GroupDiscountPercent / 100m)),
        saving = c.BasePrice - Math.Round(c.BasePrice * (1 - c.GroupDiscountPercent / 100m)),
        savingLabel = SavingLabel(c.BasePrice,
            Math.Round(c.BasePrice * (1 - c.GroupDiscountPercent / 100m)))
    };

    public static object PublicDeal(DealRow d)
    {
        decimal groupPrice = d.NegotiatedPrice
            ?? Math.Round(d.BasePrice * (1 - d.DiscountPercent / 100m));
        return new
        {
            dealId = d.DealId, vehicleId = d.VehicleId, carName = d.CarName,
            make = d.Make, model = d.Model, variant = d.Variant, year = d.Year,
            engineCapacityCc = d.EngineCapacityCc, transmission = d.Transmission,
            fuelType = d.FuelType, seats = d.Seats,
            basePrice = d.BasePrice, groupPrice, saving = d.BasePrice - groupPrice,
            dealerName = d.DealerName,
            targetGroupSize = d.TargetGroupSize, joinedCount = d.JoinedCount,
            seatsLeft = Math.Max(0, d.TargetGroupSize - d.JoinedCount),
            status = d.Status, deadlineDate = d.DeadlineDate,
            negotiatedPrice = d.NegotiatedPrice, discountPercent = Math.Round(d.DiscountPercent, 2),
            vehicleType = d.VehicleType, city = d.City, mainImageId = d.MainImageId,
            isWishlisted = d.IsWishlisted,
            imageUrl = d.MainImageId > 0 ? "api/cars/images/" + d.MainImageId + "?size=thumb" : "",
            fullImageUrl = d.MainImageId > 0 ? "api/cars/images/" + d.MainImageId : "",
            savingLabel = SavingLabel(d.BasePrice, groupPrice),
            priceLocked = d.NegotiatedPrice.HasValue,
            tokenMin = 25000, tokenMax = 50000
        };
    }

    public static object PublicQuote(QuoteRow q) => new
    {
        quoteId = q.QuoteId, dealerId = q.DealerId, dealerName = q.DealerName,
        dealId = q.DealId, carName = q.CarName, quotedPrice = q.QuotedPrice,
        discountPercent = Math.Round(q.DiscountPercent, 2), validUntil = q.ValidUntil,
        deliveryDays = q.DeliveryDays, notes = q.Notes, status = q.Status
    };
}
