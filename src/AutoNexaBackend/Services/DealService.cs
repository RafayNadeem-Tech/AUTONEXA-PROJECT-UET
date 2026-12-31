using AutoNexaBackend.Data;
using AutoNexaBackend.Exceptions;
using AutoNexaBackend.Models.Deals;

namespace AutoNexaBackend.Services;

// DealService: business rules for Modules 3-8.
// Role is checked HERE on the server (not only hidden buttons), so a
// Buyer can never run Admin or Dealer actions from a modified app.
public class DealService
{
    private readonly DatabaseHelper db;
    public DealService(DatabaseHelper db) { this.db = db; }

    private static bool IsAdmin(UserRow u) => u != null && u.Role == "Admin" && u.IsActive;
    private static bool IsDealer(UserRow u) => u != null && u.Role == "Dealer" && u.IsActive;
    private static bool IsBuyer(UserRow u) => u != null && u.Role == "Buyer" && u.IsActive;
    // Dealer accounts also get buyer features: a dealer can buy a
    // single car, join another dealer's group deal, wishlist and book.
    private static bool CanBuy(UserRow u) => u != null && u.IsActive &&
        (u.Role == "Buyer" || u.Role == "Dealer");

    // ---- Module 4: join = seat reserved, token PENDING (no money yet) ----
    public (bool Ok, string Message, int BookingId) JoinDeal(UserRow buyer, int dealId, decimal tokenAmount)
    {
        if (!CanBuy(buyer)) return (false, "Only a Buyer or Dealer account can join a group deal.", 0);
        if (buyer.IdentityStatus != "Verified")
            return (false, "Identity review required before joining a deal. " +
                "Submit your CNIC in Profile and wait for Admin review. Current status: " +
                buyer.IdentityStatus + ".", 0);
        var deal = db.GetDeal(dealId);
        if (deal == null) return (false, "Deal not found.", 0);
        if (deal.DealerId == buyer.UserId)
            return (false, "You cannot join your own dealer deal. Join another dealer's deal.", 0);
        db.ExpireStaleTokenPending(dealId); // release 48h unpaid seats (M5)
        try
        {
            var token = new Token(0, tokenAmount); // range + whole rupees check
            int bookingId = db.JoinDeal(buyer.UserId, dealId, token.Amount);
            db.Audit(buyer.UserId, "SeatReservedTokenPending",
                "Booking " + bookingId + " deal " + dealId + " token PKR " + token.Amount);
            db.Notify(buyer.UserId,
                "Seat reserved in the " + deal.CarName + " group. Token PKR " +
                token.Amount.ToString("N0") + " is TokenPending. Admin will " +
                "confirm your join. No money is marked paid yet.",
                "DealUpdate", dealId, bookingId);
            return (true, "Seat reserved. Token PKR " + token.Amount.ToString("N0") +
                " is TokenPending - no money is marked paid yet. " +
                "Admin will confirm your join.", bookingId);
        }
        catch (InvalidTokenException ex) { return (false, ex.Message, 0); }
        catch (InvalidOperationException ex) { return (false, ex.Message, 0); }
    }

    public (bool Ok, string Message) CancelBooking(UserRow buyer, int bookingId,
        string bankName = null, string accountTitle = null, string accountNumber = null)
    {
        if (!CanBuy(buyer)) return (false, "Only a Buyer or Dealer account can cancel a booking.");
        var booking = db.GetBooking(bookingId);
        if (booking == null) return (false, "Booking not found.");
        if (booking.BuyerId != buyer.UserId) return (false, "This booking is not yours.");
        if (booking.Status == "Cancelled") return (false, "This booking is already cancelled.");
        var dealForCancel = db.GetDeal(booking.DealId);
        bool needsAdmin = booking.Status is "Confirmed" or "PayOrderPending" ||
            (dealForCancel != null && dealForCancel.Status == "PriceLocked") ||
            booking.DeliveryStage != "Booked";
        if (needsAdmin)
        {
            // H5: no direct cancel/refund after price lock. Create an
            // Admin cancellation request; booking and money stay as-is.
            if (db.HasPendingCancellationRequest(bookingId))
                return (true, "Your cancellation request is already waiting for Admin review. " +
                    "Your booking is still active until Admin decides.");
            string capError = InputGuard.Check(
                (bankName, 80, "Bank name"), (accountTitle, 80, "Account title"),
                (accountNumber, 40, "Account number"));
            if (capError != null) return (false, capError);
            int requestId;
            try
            {
                requestId = db.InsertCancellationRequest(bookingId, buyer.UserId,
                    "Buyer asked to cancel after price lock/pay order",
                    bankName, accountTitle, accountNumber);
            }
            catch (InvalidOperationException)
            {
                // Parallel duplicate lost the race: friendly, not a 500.
                return (true, "Your cancellation request is already waiting for Admin review. " +
                    "Your booking is still active until Admin decides.");
            }
            db.Audit(buyer.UserId, "CancellationRequested",
                "Booking " + bookingId + " request " + requestId);
            return (true, "Cancellation request #" + requestId + " sent to Admin. " +
                "After price lock/pay order, cancellation needs Admin approval. " +
                "Your booking is still active and no refund is started yet.");
        }
        if (booking.TokenStatus == "Held" &&
            (string.IsNullOrWhiteSpace(bankName) || string.IsNullOrWhiteSpace(accountTitle) ||
             string.IsNullOrWhiteSpace(accountNumber)))
            return (false, "Token money is Held. Enter bank name, account title and account number so the refund can be paid.");
        string bankCap = InputGuard.Check(
            (bankName, 80, "Bank name"), (accountTitle, 80, "Account title"),
            (accountNumber, 40, "Account number"));
        if (bankCap != null) return (false, bankCap);
        int refundId;
        try { refundId = db.CancelBookingWithRefund(bookingId, bankName, accountTitle, accountNumber); }
        catch (InvalidOperationException ex) { return (false, ex.Message); }
        db.Audit(buyer.UserId, refundId > 0 ? "RefundRequested" : "BookingCancelledNoMoneyHeld",
            "Booking " + bookingId + (refundId > 0 ? " refund #" + refundId : " token was pending only"));
        if (refundId == 0)
        {
            db.Notify(buyer.UserId, "Booking cancelled for " + booking.CarName +
                ". No verified token money was held, so no refund is needed.", "DealUpdate", booking.DealId, bookingId);
            return (true, "Booking cancelled. No verified token money was held, so no refund is needed.");
        }
        db.Notify(buyer.UserId, "Booking cancelled for " + booking.CarName +
            ". Refund request #" + refundId + " status: Requested (not paid yet). " +
            "Flow: Requested -> Approved -> Paid to your bank account.", "Payment", booking.DealId, bookingId);
        return (true, "Booking cancelled. Refund request #" + refundId +
            " status: Requested. It is not paid yet: Admin approves, then pays to your bank.");
    }

    // ---- Module 6: pay-order record for own booking ----
    public (bool Ok, string Message) RecordPayOrder(UserRow buyer, int bookingId,
        decimal amount, string payOrderNumber, string bankName, string branch, string payableTo = null)
    {
        if (!CanBuy(buyer)) return (false, "Only a Buyer or Dealer account can record a pay order.");
        var booking = db.GetBooking(bookingId);
        if (booking == null) return (false, "Booking not found.");
        if (booking.BuyerId != buyer.UserId) return (false, "This booking is not yours.");
        if (booking.Status == "Cancelled") return (false, "This booking is cancelled.");
        if (booking.TokenStatus != "Held")
            return (false, "Token must be verified and Held before pay order. Current token status: " + booking.TokenStatus + ".");
        var deal = db.GetDeal(booking.DealId);
        if (deal == null || deal.Status != "PriceLocked")
            return (false, "Pay order opens after the group price is locked by an accepted dealer quote.");
        if (amount <= 0 || amount != Math.Floor(amount))
            return (false, "Pay order amount must be whole rupees greater than zero.");
        // H4: server computes the exact amount. PKR 1 (or any other
        // amount) can never confirm a booking.
        long expected = db.ExpectedPayOrderAmount(bookingId);
        if (expected <= 0)
            return (false, "Locked price is missing. Contact Admin before pay order.");
        if (amount != expected)
            return (false, "Pay order amount must be exactly PKR " + expected.ToString("N0") +
                " (locked price PKR " + (deal.NegotiatedPrice ?? 0).ToString("N0") +
                " minus held token PKR " + booking.TokenAmount.ToString("N0") + ").");
        string fieldCap = InputGuard.Check(
            (payOrderNumber, 40, "Pay order number"), (bankName, 80, "Bank name"),
            (branch, 80, "Branch"), (payableTo, 80, "Payable to"));
        if (fieldCap != null) return (false, fieldCap);
        string payTo = string.IsNullOrWhiteSpace(payableTo)
            ? (deal.DealerName == "To be assigned" ? "" : deal.DealerName) : payableTo.Trim();
        try
        {
            var payOrder = new AutoNexaBackend.Models.Payments.PayOrderPayment(
                0, amount, bookingId, (payOrderNumber ?? "").Trim(), (bankName ?? "").Trim(),
                (branch ?? "").Trim(), DateTime.UtcNow, payTo);
            payOrder.Validate();
        }
        catch (Exception ex) { return (false, ex.Message); }
        int paymentId = db.InsertPayOrderPayment(bookingId, amount, payOrderNumber.Trim(),
            bankName.Trim(), (branch ?? "").Trim(), payTo);
        db.Audit(buyer.UserId, "PayOrderRecordedPending", "Booking " + bookingId + " payment " + paymentId);
        db.Notify(buyer.UserId, "Pay order " + payOrderNumber.Trim() + " recorded for " +
            booking.CarName + ". Status: PendingVerification. Upload proof; booking confirms only after Admin verifies.",
            "Payment", booking.DealId, bookingId);
        return (true, "Pay order recorded as PendingVerification for exactly PKR " +
            expected.ToString("N0") + ". Upload proof in Bookings. " +
            "It is not marked paid until Admin verifies it. " +
            "Recording a new pay order replaces the old pending one.");
    }

    // ---- Module 5: dealer quote ----
    public (bool Ok, string Message, int QuoteId) SubmitQuote(UserRow dealer, int dealId,
        decimal quotedPrice, int deliveryDays, string notes)
    {
        if (!IsDealer(dealer)) return (false, "Only a Dealer account can submit a quote.", 0);
        if (!db.HasApprovedDealerApplication(dealer.UserId))
            return (false, "Dealer verification required. Submit a dealer application in Profile " +
                "and wait for Admin approval before submitting quotes.", 0);
        var deal = db.GetDeal(dealId);
        if (deal == null) return (false, "Deal not found.", 0);
        if (deal.Status is "Cancelled" or "Closed" or "PriceLocked")
            return (false, "This deal is " + deal.Status + ". Quotes are closed.", 0);
        if (deliveryDays < 1 || deliveryDays > 365)
            return (false, "Delivery days must be between 1 and 365.", 0);
        if (quotedPrice <= 0) return (false, "Quoted price must be greater than zero.", 0);
        if (quotedPrice >= deal.BasePrice)
            return (false, "Quoted price must be less than the market price, otherwise there is no group saving.", 0);
        // M6 floor: no PKR 1 quotes. Maximum group discount is 50%,
        // same cap as car/deal discount everywhere else.
        if (quotedPrice < Math.Ceiling(deal.BasePrice / 2m))
            return (false, "Quoted price is too low. Maximum group discount is 50% of market price (minimum PKR " +
                Math.Ceiling(deal.BasePrice / 2m).ToString("N0") + ").", 0);
        if (InputGuard.TooLong(notes, 500))
            return (false, "Quote notes are too long (maximum 500 characters).", 0);
        if (quotedPrice != Math.Floor(quotedPrice))
            return (false, "Quoted price must be whole rupees.", 0);
        decimal discount = Math.Round((deal.BasePrice - quotedPrice) / deal.BasePrice * 100m, 2);
        try
        {
            int quoteId = db.InsertQuote(dealer.UserId, dealId, quotedPrice, discount,
                DateTime.UtcNow.AddDays(10).ToString("yyyy-MM-dd"), deliveryDays, notes ?? "");
            db.Audit(dealer.UserId, "QuoteSubmitted", "Quote " + quoteId + " deal " + dealId);
            return (true, "Quote submitted: PKR " + quotedPrice.ToString("N0") +
                " (" + discount + "% saving). Valid 10 days. Admin will review it.", quoteId);
        }
        catch (MySqlConnector.MySqlException ex) when (ex.Number == 1062)
        {
            return (false, "You already have a pending quote for this deal. Edit or withdraw it first.", 0);
        }
    }

    // ---- Module 5/8: admin accepts best quote -> price locked ----
    public (bool Ok, string Message) AcceptQuote(UserRow admin, int quoteId,
        string overrideReason = null)
    {
        if (!IsAdmin(admin)) return (false, "Only Admin can accept a quote.");
        var quote = db.GetQuote(quoteId);
        if (quote == null) return (false, "Quote not found.");
        if (quote.Status != "Pending") return (false, "This quote is already " + quote.Status + ".");
        if (DateTime.TryParse(quote.ValidUntil, out var valid) && valid.Date < DateTime.UtcNow.Date)
            return (false, "This quote expired on " + quote.ValidUntil + ". Ask dealer for a fresh quote.");
        var deal = db.GetDeal(quote.DealId);
        if (deal == null || deal.Status is "Cancelled" or "Closed" or "PriceLocked")
            return (false, "This deal is " + (deal == null ? "missing" : deal.Status) + ". Quote cannot be accepted now.");
        if (quote.QuotedPrice < Math.Ceiling(deal.BasePrice / 2m))
            return (false, "Quote is below the 50% floor and cannot be accepted.");
        // M6: locking before the group is full closes joining forever.
        // Admin may override only with a written reason (audited).
        bool groupFull = deal.JoinedCount >= deal.TargetGroupSize;
        if (!groupFull && string.IsNullOrWhiteSpace(overrideReason))
            return (false, "Group is not full yet (" + deal.JoinedCount + " of " +
                deal.TargetGroupSize + "). Locking now closes joining. " +
                "Wait for the group to fill, or accept again with an override reason.");
        if (InputGuard.TooLong(overrideReason, 500))
            return (false, "Override reason is too long (maximum 500 characters).");
        db.AcceptQuote(quote);
        db.Audit(admin.UserId, "QuoteAccepted", "Quote " + quoteId + " deal " + quote.DealId +
            " price " + quote.QuotedPrice +
            (groupFull ? "" : " OVERRIDE group not full: " + InputGuard.Clean(overrideReason, 500)));
        return (true, "Quote accepted. " + quote.CarName + " price locked at PKR " +
            quote.QuotedPrice.ToString("N0") + " (" + quote.DiscountPercent.ToString("0.##") + "% saving).");
    }

    // ---- Module 8: admin car / deal / user management ----
    public (bool Ok, string Message, int CarId) AddCar(UserRow admin, string make, string model,
        int year, decimal price, string colour, string type, string variant,
        string transmission = "Automatic", int engineCc = 0, string fuelType = "Petrol", int seats = 5,
        decimal discount = 0, int deliveryDays = 60, int mileageKm = 0, string condition = "",
        string city = "", string priceSource = "", string priceDate = "", string features = "",
        string conditionNotes = "")
    {
        if (!IsAdmin(admin)) return (false, "Only Admin can add a car.", 0);
        string error = ValidateCar(make, model, year, price, discount, seats, engineCc);
        if (error != null) return (false, error, 0);
        string t = type == "Used" ? "Used" : "New";
        int id = db.InsertCar(make.Trim(), model.Trim(), year, price, (colour ?? "").Trim(), t,
            (variant ?? "").Trim(), string.IsNullOrWhiteSpace(transmission) ? "Automatic" : transmission.Trim(),
            engineCc, discount, deliveryDays < 1 ? 60 : deliveryDays, mileageKm,
            string.IsNullOrWhiteSpace(condition) ? (t == "Used" ? "Good" : "") : condition.Trim(),
            t == "Used" ? "Pending" : "",
            string.IsNullOrWhiteSpace(fuelType) ? "Petrol" : fuelType.Trim(), seats,
            city, priceSource, priceDate, features, conditionNotes);
        db.Audit(admin.UserId, "CarAdded", "Car " + id + " " + make + " " + model);
        return (true, "Car added: " + make + " " + model + " " + variant + ". Add pictures next.", id);
    }

    // Dealer adds own car: hidden + Pending until Admin approves.
    public (bool Ok, string Message, int CarId) DealerAddCar(UserRow dealer, string make,
        string model, int year, decimal price, string colour, string type, string variant,
        string transmission = "Automatic", int engineCc = 0, string fuelType = "Petrol",
        int seats = 5, decimal discount = 0, int deliveryDays = 60, int mileageKm = 0,
        string condition = "", string city = "", string priceSource = "",
        string priceDate = "", string features = "", string conditionNotes = "")
    {
        if (!IsDealer(dealer) || !db.HasApprovedDealerApplication(dealer.UserId))
            return (false, "Only an approved Dealer can add a dealer car. " +
                "Submit a dealer application and wait for Admin approval.", 0);
        if (db.CountPendingDealerCars(dealer.UserId) >= 10)
            return (false, "You already have 10 cars waiting for Admin approval. " +
                "Wait for review before adding more.", 0);
        if (db.CountDealerCars(dealer.UserId) >= 50)
            return (false, "Dealer car limit reached (50 cars). Contact Admin.", 0);
        string error = ValidateCar(make, model, year, price, discount, seats, engineCc);
        if (error != null) return (false, error, 0);
        string t = type == "Used" ? "Used" : "New";
        int id;
        try
        {
            id = db.InsertCar(make.Trim(), model.Trim(), year, price, (colour ?? "").Trim(), t,
            (variant ?? "").Trim(),
            string.IsNullOrWhiteSpace(transmission) ? "Automatic" : transmission.Trim(),
            engineCc, discount, deliveryDays < 1 ? 60 : deliveryDays, mileageKm,
            string.IsNullOrWhiteSpace(condition) ? (t == "Used" ? "Good" : "") : condition.Trim(),
            t == "Used" ? "Pending" : "",
            string.IsNullOrWhiteSpace(fuelType) ? "Petrol" : fuelType.Trim(), seats,
            city, priceSource, priceDate, features, conditionNotes,
            ownerUserId: dealer.UserId, approvalStatus: "Pending", isAvailable: false);
        }
        catch (InvalidOperationException ex) { return (false, ex.Message, 0); }
        db.Audit(dealer.UserId, "DealerCarSubmitted", "Car " + id + " pending Admin approval");
        return (true, "Car submitted. It stays hidden until Admin approves. Add pictures next.", id);
    }

    public static string ValidateCar(string make, string model, int year, decimal price,
        decimal discount, int seats, int engineCc)
    {
        if (string.IsNullOrWhiteSpace(make) || string.IsNullOrWhiteSpace(model))
            return "Please enter make and model.";
        if (make.Length > 40 || model.Length > 60) return "Make/model text is too long.";
        if (price > 1_000_000_000m) return "Price is too large.";
        if (year < 1990 || year > DateTime.Now.Year + 1) return "Year is not valid.";
        if (price <= 0 || price != Math.Floor(price)) return "Price must be whole rupees greater than zero.";
        if (discount < 0 || discount > 50) return "Group discount must be between 0 and 50 percent.";
        if (seats < 2 || seats > 15) return "Seats must be between 2 and 15.";
        if (engineCc < 0 || engineCc > 10000) return "Engine cc is not valid.";
        return null;
    }

    public (bool Ok, string Message, int DealId) CreateDeal(UserRow admin, int vehicleId,
        int targetGroupSize, string deadline, decimal discount)
    {
        if (!IsAdmin(admin)) return (false, "Only Admin can create a deal.", 0);
        var dealCar = db.GetCar(vehicleId);
        if (dealCar == null) return (false, "Please select a car.", 0);
        if (dealCar.ApprovalStatus != "Approved" || !dealCar.IsAvailable)
            return (false, "This car is not approved/visible yet. Approve it first.", 0);
        if (targetGroupSize < 2 || targetGroupSize > 100)
            return (false, "Target group size must be between 2 and 100.", 0);
        if (!DateTime.TryParse(deadline, out var dl) || dl.Date < DateTime.UtcNow.Date)
            return (false, "Deadline must be a future date, for example 2027-01-31.", 0);
        if (discount < 0 || discount > 50) return (false, "Discount percent must be between 0 and 50.", 0);
        int id = db.InsertDeal(vehicleId, null, targetGroupSize, dl.ToString("yyyy-MM-dd"), discount);
        return (true, "Group deal created and open for joining.", id);
    }

    public (bool Ok, string Message) CloseDeal(UserRow admin, int dealId)
    {
        if (!IsAdmin(admin)) return (false, "Only Admin can close a deal.");
        var deal = db.GetDeal(dealId);
        if (deal == null) return (false, "Deal not found.");
        if (deal.Status is "Cancelled" or "Closed")
            return (false, "This deal is already " + deal.Status + ".");
        try
        {
            if (deal.JoinedCount < deal.TargetGroupSize)
                throw new GroupNotFullException(
                    "Group has " + deal.JoinedCount + " of " + deal.TargetGroupSize +
                    " buyers. Cannot close the deal yet.");
        }
        catch (GroupNotFullException ex) { return (false, ex.Message); }
        db.SetDealStatus(dealId, "Closed");
        db.Audit(admin.UserId, "DealClosed", "Deal " + dealId);
        return (true, "Deal closed. Group is full.");
    }

    public (bool Ok, string Message) CancelDeal(UserRow admin, int dealId)
    {
        if (!IsAdmin(admin)) return (false, "Only Admin can cancel a deal.");
        var deal = db.GetDeal(dealId);
        if (deal == null) return (false, "Deal not found.");
        if (deal.Status == "Cancelled") return (false, "This deal is already Cancelled.");
        db.CancelDealWithRefunds(dealId);
        db.Audit(admin.UserId, "DealCancelled", "Deal " + dealId);
        return (true, "Deal cancelled. Pending seats cancelled; verified Held tokens now have refund requests (Requested, not paid yet).");
    }

    public (bool Ok, string Message) AdminVerifyUser(UserRow admin, int userId)
    {
        if (!IsAdmin(admin)) return (false, "Only Admin can verify users.");
        var target = db.GetUserById(userId);
        if (target == null) return (false, "User not found.");
        if (target.IsEmailVerified) return (true, "User is already verified. Nothing changed.");
        db.VerifyUserAccount(userId);
        db.Audit(admin.UserId, "UserVerified", "User " + userId);
        return (true, "User verified.");
    }

    // Admin confirms a join directly. Payment-proof upload is
    // temporarily removed, so this confirms the JOIN only: token
    // stays TokenPending, no money is marked paid, no receipt.
    public (bool Ok, string Message) AdminConfirmJoin(UserRow admin, int bookingId)
    {
        if (!IsAdmin(admin)) return (false, "Only Admin can confirm joins.");
        var booking = db.GetBooking(bookingId);
        if (booking == null) return (false, "Booking not found.");
        try
        {
            string result = db.AdminConfirmBooking(bookingId);
            if (result == "AlreadyConfirmed")
                return (true, "This join is already confirmed. Nothing changed.");
            db.Audit(admin.UserId, "JoinConfirmedByAdmin",
                "Booking " + bookingId + " buyer " + booking.BuyerId +
                " (token still TokenPending, no money marked paid)");
            db.Notify(booking.BuyerId,
                "Admin confirmed your join for " + booking.CarName +
                ". Your token is still TokenPending - no money is marked paid yet.",
                "DealUpdate", booking.DealId, bookingId);
            return (true, "Join confirmed. Token stays TokenPending - " +
                "no money is marked paid and no receipt is issued.");
        }
        catch (InvalidOperationException ex) { return (false, ex.Message); }
    }

    // Admin cancels a booking (full control). Held money goes to the
    // refund flow; pending token is simply cancelled, no refund.
    public (bool Ok, string Message) AdminCancelBooking(UserRow admin, int bookingId)
    {
        if (!IsAdmin(admin)) return (false, "Only Admin can cancel bookings.");
        var booking = db.GetBooking(bookingId);
        if (booking == null) return (false, "Booking not found.");
        if (booking.Status == "Cancelled")
            return (true, "This booking is already cancelled. Nothing changed.");
        try
        {
            int refundId = db.CancelBookingWithRefund(bookingId, force: true);
            db.Audit(admin.UserId, "BookingCancelledByAdmin",
                "Booking " + bookingId + " buyer " + booking.BuyerId);
            db.Notify(booking.BuyerId,
                "Admin cancelled your booking for " + booking.CarName + ". " +
                (refundId > 0
                    ? "Your held token refund is Requested (not paid yet)."
                    : "No verified token money was held, so no refund is needed."),
                "DealUpdate", booking.DealId, bookingId);
            return (true, refundId > 0
                ? "Booking cancelled. Refund requested for held token."
                : "Booking cancelled. No verified money was held.");
        }
        catch (InvalidOperationException ex) { return (false, ex.Message); }
    }

    public (bool Ok, string Message) AdminSetUserActive(UserRow admin, int userId, bool active)
    {
        if (!IsAdmin(admin)) return (false, "Only Admin can change user status.");
        if (admin.UserId == userId) return (false, "You cannot deactivate your own admin account.");
        if (db.GetUserById(userId) == null) return (false, "User not found.");
        db.SetUserActive(userId, active);
        db.Audit(admin.UserId, active ? "UserActivated" : "UserDeactivated", "User " + userId);
        return (true, active ? "User activated." : "User deactivated. They cannot login now.");
    }

    public (bool Ok, string Message) AdminSetUserRole(UserRow admin, int userId, string role)
    {
        if (!IsAdmin(admin)) return (false, "Only Admin can change roles.");
        // Only ONE Admin exists (created in first-run setup). Nobody can
        // be promoted to Admin, and the Admin role cannot be removed here.
        if (role == "Admin") return (false, "There is only one Admin. A second Admin cannot be created.");
        if (role is not ("Buyer" or "Dealer")) return (false, "Role is not valid.");
        if (admin.UserId == userId) return (false, "You cannot change your own role.");
        var target = db.GetUserById(userId);
        if (target != null && target.Role == "Admin") return (false, "The Admin role cannot be changed.");
        if (db.GetUserById(userId) == null) return (false, "User not found.");
        db.SetUserRole(userId, role);
        db.Audit(admin.UserId, "RoleChanged", "User " + userId + " -> " + role);
        return (true, "Role changed to " + role + ". User should login again.");
    }
}
