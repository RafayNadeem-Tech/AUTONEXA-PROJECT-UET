namespace AutoNexaBackend.Data;

// Simple records that carry database rows to the pages.
// They are not OOP model classes; the model classes are in Models/.
// Extra *Text properties only format values for display (binding).
public record UserRow(int UserId, string FullName, string Email, string PhoneNumber,
    string PasswordHash, string Salt, bool IsEmailVerified, string Role, bool IsActive,
    string CnicMasked = "", string IdentityStatus = "NotSubmitted", string ReferralCode = "",
    int? ReferredByUserId = null)
{
    public string StatusText => (IsActive ? "Active" : "Deactivated") + " | " +
        (IsEmailVerified ? "Email verified" : "Email NOT verified");
    public string RoleText => Role + "  |  " + Email;
}

public record CarRow(int VehicleId, string Make, string Model, int Year, decimal BasePrice,
    string Colour, bool IsAvailable, string VehicleType, string Variant, string Transmission,
    int EngineCapacityCc, decimal GroupDiscountPercent, int EstimatedDeliveryDays,
    int MileageKm, string Condition, string InspectionStatus, string FuelType = "Petrol", int Seats = 5,
    string City = "", string PriceSource = "", string PriceDate = "", string Features = "",
    string ConditionNotes = "", int MainImageId = 0, int? OwnerUserId = null,
    string ApprovalStatus = "Approved", string OwnerName = "", bool IsFavourite = false)
{
    public string Title => Make + " " + Model + " " + Variant;
    public string PriceText => "PKR " + BasePrice.ToString("N0");
    public string DetailText => Year + "  |  " + Colour + "  |  " + VehicleType +
        (VehicleType == "Used"
            ? "  |  " + MileageKm.ToString("N0") + " km  |  " + Condition
            : "  |  " + Transmission + "  |  " + EngineCapacityCc + "cc");
}

public record DealRow(int DealId, int VehicleId, string CarName, decimal BasePrice,
    int? DealerId, string DealerName, int TargetGroupSize, int JoinedCount, string Status,
    string DeadlineDate, decimal? NegotiatedPrice, decimal DiscountPercent, decimal CommissionPercent,
    string Make = "", string Model = "", string Variant = "", int Year = 0, int EngineCapacityCc = 0,
    string Transmission = "", string FuelType = "Petrol", int Seats = 5,
    int MainImageId = 0, string City = "", string VehicleType = "New", bool IsWishlisted = false)
{
    // ProgressBar needs 0.0 to 1.0.
    public double Progress => TargetGroupSize == 0 ? 0 :
        Math.Min(1.0, (double)JoinedCount / TargetGroupSize);
    public string ProgressText => JoinedCount + " of " + TargetGroupSize + " buyers joined";
    public string PriceText => NegotiatedPrice.HasValue
        ? "Locked price: PKR " + NegotiatedPrice.Value.ToString("N0")
        : "Market price: PKR " + BasePrice.ToString("N0");
    public string SavingText => "Group saving target: " + DiscountPercent + "%  |  Dealer: " + DealerName;
    public string DeadlineText => "Deadline: " + DeadlineDate + "  |  Status: " + Status;
}

public record BookingRow(int BookingId, int BuyerId, string BuyerName, int DealId, string CarName,
    string BookingDate, string Status, decimal TokenAmount, string TokenStatus, int TokenId,
    string DeliveryStage = "Booked", string ProofStatus = "")
{
    public string TokenText => "Token PKR " + TokenAmount.ToString("N0") + "  |  Token: " + TokenStatus;
    public string StatusText => "Booking: " + Status + "  |  " + ShortDate(BookingDate);
    private static string ShortDate(string d) =>
        DateTime.TryParse(d, out var dt) ? dt.ToString("dd MMM yyyy") : d;
}

public record QuoteRow(int QuoteId, int DealerId, string DealerName, int DealId, string CarName,
    decimal QuotedPrice, decimal DiscountPercent, string ValidUntil, int DeliveryDays,
    string Notes, string Status)
{
    public string PriceText => "PKR " + QuotedPrice.ToString("N0") + "  (" + DiscountPercent + "% saving)";
    public string DetailText => DealerName + "  |  Delivery " + DeliveryDays + " days  |  Valid till " + ValidUntil;
    public string StatusText => "Quote status: " + Status + (string.IsNullOrWhiteSpace(Notes) ? "" : "  |  " + Notes);
}

public record NotificationRow(int NotificationId, string Message, string Type,
    string SentDate, bool IsRead, int? RelatedDealId = null, int? RelatedBookingId = null)
{
    public string DateText => (IsRead ? "Read" : "NEW") + "  |  " + Type + "  |  " +
        (DateTime.TryParse(SentDate, out var dt) ? dt.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt") : SentDate);
}

public record ReceiptRow(int ReceiptId, int PaymentId, string ReceiptNumber,
    string IssuedDate, decimal Amount, string IssuedTo, string PaymentType)
{
    public string AmountText => "PKR " + Amount.ToString("N0");
    public string DateText => DateTime.TryParse(IssuedDate, out var dt)
        ? dt.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt") : IssuedDate;
}

public record PaymentRow(int PaymentId, int BookingId, decimal Amount, string PaymentDate,
    string Status, string PaymentType, string ReceiptNumber, string PayOrderNumber, string BankName)
{
    public string DetailText => PaymentType + "  |  PKR " + Amount.ToString("N0") + "  |  " + Status +
        (PaymentType == "PayOrder" ? "  |  Pay order " + PayOrderNumber + " (" + BankName + ")" : "  |  " + ReceiptNumber);
}

public record StatsRow(int TotalUsers, int LiveDeals, int TotalBookings,
    decimal TokensHeld, decimal CommissionEstimate);

public record AuditRow(int AuditId, string ActorName, string Action, string Details, string CreatedDate);
public record DealerApplicationRow(int ApplicationId, int UserId, string UserName, string Email,
    string ShopName, string Address, string City, string Phone, string DocumentNote,
    string Status, string CreatedDate, string ReviewNote, int DocumentCount = 0);
public record RefundRow(int RefundId, int BookingId, int UserId, string UserName, string CarName,
    string Reason, string Status, string RequestedDate, string ProcessedDate, string AdminNote,
    decimal TokenAmount, string BankName = "", string AccountTitle = "", string AccountNumberMasked = "");
public record PaymentProofRow(int ProofId, int BookingId, int UserId, string UserName, string FileName,
    string ContentType, int SizeBytes, string Status, string UploadedDate, string AdminNote, string Purpose = "Token",
    int? PaymentId = null, string StoredPath = "", string FileHash = "",
    long ExpectedAmount = 0, int DuplicateCount = 0);
public record CancellationRow(int RequestId, int BookingId, int UserId, string UserName,
    string CarName, string Reason, string Status, string CreatedDate, string ReviewNote);
public record TicketRow(int TicketId, int UserId, string UserName, string Subject, string Message,
    string Status, string CreatedDate, string Category = "General");
public record TicketReplyRow(int ReplyId, int TicketId, string UserName, string Role,
    string Message, string CreatedDate);
public record InspectionRow(int InspectionId, int VehicleId, string InspectorName, string InspectionDate,
    int CheckpointsPassed, int TotalCheckpoints, string Result, string ReportNotes, string Checklist = "");

public record CarImageRow(int ImageId, int VehicleId, string FileName, string ContentType,
    int SizeBytes, string StoredPath, int SortOrder, bool IsMain, string UploadedDate);
public record DealerDocumentRow(int DocumentId, int ApplicationId, int UserId, string FileName,
    string ContentType, int SizeBytes, string StoredPath, string Status, string UploadedDate);
public record SavedSearchRow(int SearchId, int UserId, string Name, string QueryText,
    string FiltersJson, string CreatedDate);
public record FavouriteCarRow(int VehicleId, string CreatedDate);
