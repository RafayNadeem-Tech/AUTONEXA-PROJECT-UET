using System.Security.Cryptography;
using AutoNexaBackend.Services;
using MySqlConnector;

namespace AutoNexaBackend.Data;

// Security/performance database methods (partial class, third file):
// password-verified OTP attempts (H1), per-account OTP caps (H7),
// account+IP lockout (M4), quotas (H6), seat/unverified expiry (M5/M3),
// cancellation requests after price lock (H5), refund re-request (M2).
public partial class DatabaseHelper
{
    // Database timestamps are ISO 8601 UTC strings. Keep arithmetic with
    // UtcNow independent of the server's local time zone.
    internal static DateTime ParseUtc(string timestamp) =>
        DateTimeOffset.Parse(timestamp, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal).UtcDateTime;

    // ---------- Auth attempts: OTP is bound to one verified step ----------
    // Login attempt is created ONLY after the password check passes.
    // The phone receives a random attempt id; the database stores only
    // its HMAC hash. login-otp without this id can never get a session,
    // so a stolen OTP email alone is not enough (H1).
    public string CreateAuthAttempt(int userId, string purpose)
    {
        string plain = PasswordHasher.NewSessionToken();
        string hash = HashPepper.Hmac("attempt", plain);
        Execute(@"INSERT INTO AuthAttempts(AttemptHash,UserId,Purpose,ExpiryTime,
                CreatedTime,LastSentTime,ResendCount,IsUsed)
            VALUES(@h,@u,@p,@e,@c,@c,0,0)",
            ("@h", hash), ("@u", userId), ("@p", purpose),
            ("@e", DateTime.UtcNow.AddMinutes(15).ToString("o")),
            ("@c", DateTime.UtcNow.ToString("o")));
        return plain;
    }

    public static string AttemptHashOf(string plainAttemptId)
        => string.IsNullOrWhiteSpace(plainAttemptId) ? null
            : HashPepper.Hmac("attempt", plainAttemptId.Trim());

    public bool IsAuthAttemptValid(string plainAttemptId, int userId, string purpose)
    {
        string hash = AttemptHashOf(plainAttemptId);
        if (hash == null) return false;
        return ScalarLong(@"SELECT COUNT(*) FROM AuthAttempts WHERE AttemptHash=@h
                AND UserId=@u AND Purpose=@p AND IsUsed=0 AND ExpiryTime>@now",
            ("@h", hash), ("@u", userId), ("@p", purpose),
            ("@now", DateTime.UtcNow.ToString("o"))) > 0;
    }

    public void ConsumeAuthAttempt(string plainAttemptId)
    {
        string hash = AttemptHashOf(plainAttemptId);
        if (hash != null)
            Execute("UPDATE AuthAttempts SET IsUsed=1 WHERE AttemptHash=@h", ("@h", hash));
    }

    // Resend inside one attempt: 60-second cooldown, maximum 5 resends,
    // attempt life extends to 15 minutes from the last send.
    public (bool Ok, int WaitSeconds) TryMarkAttemptResent(string plainAttemptId)
    {
        string hash = AttemptHashOf(plainAttemptId);
        if (hash == null) return (false, 60);
        return InTransaction((c, tx) =>
        {
            string lastSent = Convert.ToString(ScalarText(c, tx,
                "SELECT LastSentTime FROM AuthAttempts WHERE AttemptHash=@h AND IsUsed=0 FOR UPDATE",
                ("@h", hash)) ?? "");
            long resends = Scalar(c, tx,
                "SELECT COALESCE((SELECT ResendCount FROM AuthAttempts WHERE AttemptHash=@h),99)",
                ("@h", hash));
            if (lastSent == "" || resends >= 5) return (false, 60);
            double waited = (DateTime.UtcNow - ParseUtc(lastSent)).TotalSeconds;
            if (waited < 60) return (false, 60 - (int)waited);
            Exec(c, tx, @"UPDATE AuthAttempts SET LastSentTime=@now,ResendCount=ResendCount+1,
                    ExpiryTime=@e WHERE AttemptHash=@h",
                ("@now", DateTime.UtcNow.ToString("o")),
                ("@e", DateTime.UtcNow.AddMinutes(15).ToString("o")), ("@h", hash));
            return (true, 0);
        });
    }

    // Per-account OTP cap across ALL purposes (H7): stops email bombing
    // and Gmail quota exhaustion even from rotating IP addresses.
    public long OtpCountSince(int userId, int hours)
        => ScalarLong("SELECT COUNT(*) FROM OtpCodes WHERE UserId=@u AND CreatedTime>@since",
            ("@u", userId), ("@since", DateTime.UtcNow.AddHours(-hours).ToString("o")));

    public bool OtpCapReached(int userId)
        => OtpCountSince(userId, 1) >= 5 || OtpCountSince(userId, 24) >= 10;

    // ---------- Account+IP lockout (M4) ----------
    // 5 wrong passwords from one IP locks THAT IP for this account for
    // 15 minutes. The real owner on another network can still login, so
    // a stranger cannot keep the single Admin locked out forever.
    public bool IsIpLockedForUser(int userId, string ipHash)
    {
        if (string.IsNullOrEmpty(ipHash)) return false;
        string until = Convert.ToString(ScalarTextSingle(
            "SELECT COALESCE(LockedUntil,'') FROM LoginFailures WHERE UserId=@u AND IpHash=@ip",
            ("@u", userId), ("@ip", ipHash)) ?? "");
        return until != "" && ParseUtc(until) > DateTime.UtcNow;
    }

    private object ScalarTextSingle(string sql, params (string, object?)[] p)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in p) Add(cmd, n, v);
        return cmd.ExecuteScalar();
    }

    // Increment under a row lock (H2): parallel guesses serialise on
    // the LoginFailures row (or the Users row for the first failure),
    // so they cannot lose updates or multiply the allowed tries.
    // (A one-statement upsert would misread its own assignments in
    // MySQL, which evaluates UPDATE assignments left-to-right.)
    public void RecordFailedLoginIp(int userId, string ipHash)
    {
        string now = DateTime.UtcNow.ToString("o");
        string locked = DateTime.UtcNow.AddMinutes(15).ToString("o");
        string ip = ipHash ?? "";
        InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT UserId FROM Users WHERE UserId=@u FOR UPDATE",
                ("@u", userId));
            int failCount = 1; string lockedUntil = null;
            using (var cmd = c.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"SELECT FailCount,COALESCE(LockedUntil,'')
                    FROM LoginFailures WHERE UserId=@u AND IpHash=@ip FOR UPDATE";
                Add(cmd, "@u", userId); Add(cmd, "@ip", ip);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    string until = S(r, 1);
                    bool lockExpired = until != "" &&
                        string.CompareOrdinal(until, now) <= 0;
                    failCount = lockExpired ? 1 : I(r, 0) + 1;
                }
            }
            if (failCount >= 5) lockedUntil = locked;
            Exec(c, tx, @"INSERT INTO LoginFailures(UserId,IpHash,FailCount,LockedUntil,LastFailure)
                    VALUES(@u,@ip,@n,@locked,@now)
                ON DUPLICATE KEY UPDATE FailCount=VALUES(FailCount),
                    LockedUntil=VALUES(LockedUntil), LastFailure=VALUES(LastFailure)",
                ("@u", userId), ("@ip", ip), ("@n", failCount),
                ("@locked", lockedUntil), ("@now", now));
        });
        // Keep the legacy account counter in step with one atomic update.
        Execute(@"UPDATE Users SET
                LockoutUntil=CASE WHEN FailedLoginCount+1>=5 THEN @locked ELSE LockoutUntil END,
                FailedLoginCount=FailedLoginCount+1
            WHERE UserId=@u", ("@u", userId), ("@locked", locked));
    }

    public void ResetFailedLoginsIp(int userId, string ipHash)
    {
        Execute("DELETE FROM LoginFailures WHERE UserId=@u AND IpHash=@ip",
            ("@u", userId), ("@ip", ipHash ?? ""));
        ResetFailedLogins(userId);
    }

    // Terminal-only rescue: unlock-account command in Program.cs.
    public bool UnlockAccountByEmail(string email)
    {
        var user = GetUserByEmail(email ?? "");
        if (user == null) return false;
        Execute("DELETE FROM LoginFailures WHERE UserId=@u", ("@u", user.UserId));
        ResetFailedLogins(user.UserId);
        Audit(user.UserId, "AccountUnlockedFromTerminal", "Lockout cleared from server terminal");
        return true;
    }

    // ---------- Quotas (H6): authenticated abuse limits ----------
    public long CountPendingProofs(int bookingId)
        => ScalarLong("SELECT COUNT(*) FROM PaymentProofs WHERE BookingId=@b AND Status='Pending'",
            ("@b", bookingId));
    public long CountProofs(int bookingId)
        => ScalarLong("SELECT COUNT(*) FROM PaymentProofs WHERE BookingId=@b", ("@b", bookingId));
    public long CountDealerDocuments(int userId)
        => ScalarLong("SELECT COUNT(*) FROM DealerDocuments WHERE UserId=@u", ("@u", userId));
    public long CountTicketsToday(int userId)
        => ScalarLong("SELECT COUNT(*) FROM SupportTickets WHERE UserId=@u AND CreatedDate>@since",
            ("@u", userId), ("@since", DateTime.UtcNow.AddDays(-1).ToString("o")));
    public long CountTicketRepliesToday(int userId)
        => ScalarLong("SELECT COUNT(*) FROM TicketReplies WHERE UserId=@u AND CreatedDate>@since",
            ("@u", userId), ("@since", DateTime.UtcNow.AddDays(-1).ToString("o")));
    public long CountSavedSearches(int userId)
        => ScalarLong("SELECT COUNT(*) FROM SavedSearches WHERE UserId=@u", ("@u", userId));
    public long CountPendingDealerCars(int userId)
        => ScalarLong("SELECT COUNT(*) FROM Vehicles WHERE OwnerUserId=@u AND ApprovalStatus='Pending'",
            ("@u", userId));
    public long CountDealerCars(int userId)
        => ScalarLong("SELECT COUNT(*) FROM Vehicles WHERE OwnerUserId=@u", ("@u", userId));
    public long CountFavourites(int userId)
        => ScalarLong("SELECT COUNT(*) FROM FavouriteCars WHERE UserId=@u", ("@u", userId));
    public long CountWishlist(int userId)
        => ScalarLong("SELECT COUNT(*) FROM Wishlist WHERE UserId=@u", ("@u", userId));
    public long CountPendingDealerApplications(int userId)
        => ScalarLong("SELECT COUNT(*) FROM DealerApplications WHERE UserId=@u AND Status='Pending'",
            ("@u", userId));
    public long CountDealerApplicationsToday(int userId)
        => ScalarLong("SELECT COUNT(*) FROM DealerApplications WHERE UserId=@u AND CreatedDate>@since",
            ("@u", userId), ("@since", DateTime.UtcNow.AddDays(-1).ToString("o")));

    // Total stored upload bytes known to the database (disk-fill guard).
    public long UploadBytesTotal() => ScalarLong(
        @"SELECT (SELECT COALESCE(SUM(SizeBytes),0) FROM PaymentProofs) +
                 (SELECT COALESCE(SUM(SizeBytes),0) FROM DealerDocuments) +
                 (SELECT COALESCE(SUM(SizeBytes),0) FROM CarImages)");

    public bool UploadQuotaReached()
    {
        long maxMb = long.TryParse(
            Environment.GetEnvironmentVariable("AUTONEXA_MAX_UPLOAD_MB"), out var mb) && mb > 0
            ? mb : 2048;
        return UploadBytesTotal() >= maxMb * 1024 * 1024;
    }

    public bool HasLiveDealForCar(int vehicleId)
        => ScalarLong(@"SELECT COUNT(*) FROM GroupDeals WHERE VehicleId=@v
                AND Status IN ('Open','PriceLocked')", ("@v", vehicleId)) > 0;

    // ---------- Money helpers (H4/M8) ----------
    // The one pending payment a proof must bind to, for this purpose.
    public (int PaymentId, long Amount) PendingPaymentFor(int bookingId, string purpose)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT PaymentId,Amount FROM Payments WHERE BookingId=@b
            AND PaymentType=@t AND Status='PendingVerification'
            ORDER BY PaymentId DESC LIMIT 1";
        Add(cmd, "@b", bookingId);
        Add(cmd, "@t", purpose == "PayOrder" ? "PayOrder" : "Token");
        using var r = cmd.ExecuteReader();
        return r.Read() ? (I(r, 0), L(r, 1)) : (0, 0);
    }

    // Server-computed pay-order amount: locked price minus held token.
    // The buyer can never choose a smaller amount (H4: PKR 1 pay-order).
    public long ExpectedPayOrderAmount(int bookingId)
        => ScalarLong(@"SELECT COALESCE((SELECT d.NegotiatedPrice FROM Bookings b
                JOIN GroupDeals d ON d.DealId=b.DealId WHERE b.BookingId=@b),0) -
            COALESCE((SELECT Amount FROM Tokens WHERE BookingId=@b AND Status='Held'),0)",
            ("@b", bookingId));

    public bool ProofHashVerifiedElsewhere(string fileHash, int bookingId)
        => !string.IsNullOrEmpty(fileHash) && ScalarLong(
            @"SELECT COUNT(*) FROM PaymentProofs WHERE FileHash=@h
                AND Status='Verified' AND BookingId<>@b",
            ("@h", fileHash), ("@b", bookingId)) > 0;

    // ---------- Expiry jobs (M3/M5) ----------
    // Unpaid TokenPending seats expire after 48 hours (proof pending
    // review extends to 7 days so Admin delay never punishes a payer).
    // Released seats notify wishlist buyers.
    public int ExpireStaleTokenPending(int? dealId = null)
    {
        var stale = new List<(int BookingId, int BuyerId, int DealId)>();
        using (var c = Open())
        {
            using var cmd = c.CreateCommand();
            cmd.CommandText = @"SELECT b.BookingId,b.BuyerId,b.DealId FROM Bookings b
                JOIN Tokens t ON t.BookingId=b.BookingId
                WHERE b.Status='TokenPending' AND t.Status='TokenPending'
                  AND (@deal IS NULL OR b.DealId=@deal)
                  AND COALESCE(b.TokenDeadline,'')<>'' AND b.TokenDeadline<@now
                  AND NOT EXISTS (SELECT 1 FROM PaymentProofs p
                      WHERE p.BookingId=b.BookingId AND p.Status='Pending'
                        AND p.UploadedDate>@proofSince)";
            Add(cmd, "@deal", dealId);
            Add(cmd, "@now", DateTime.UtcNow.ToString("o"));
            Add(cmd, "@proofSince", DateTime.UtcNow.AddDays(-7).ToString("o"));
            using var r = cmd.ExecuteReader();
            while (r.Read()) stale.Add((I(r, 0), I(r, 1), I(r, 2)));
        }
        foreach (var (bookingId, buyerId, staleDealId) in stale)
        {
            InTransaction((c, tx) =>
            {
                long changed = Exec(c, tx,
                    "UPDATE Bookings SET Status='Cancelled',UpdatedDate=@d WHERE BookingId=@id AND Status='TokenPending'",
                    ("@d", DateTime.UtcNow.ToString("o")), ("@id", bookingId));
                if (changed == 0) return;
                Exec(c, tx, "UPDATE Tokens SET Status='Cancelled' WHERE BookingId=@id", ("@id", bookingId));
                Exec(c, tx, @"UPDATE Payments SET Status='Rejected' WHERE BookingId=@id
                    AND PaymentType='Token' AND Status='PendingVerification'", ("@id", bookingId));
                Exec(c, tx, @"UPDATE PaymentProofs SET Status='Rejected',
                    AdminNote='Seat expired: token proof was not verified in time'
                    WHERE BookingId=@id AND Status='Pending'", ("@id", bookingId));
                Exec(c, tx, @"INSERT INTO Notifications(UserId,Message,Type,SentDate,IsRead,RelatedDealId,RelatedBookingId)
                    VALUES(@u,@m,'DealUpdate',@d,0,@deal,@b)",
                    ("@u", buyerId), ("@deal", staleDealId), ("@b", bookingId),
                    ("@d", DateTime.UtcNow.ToString("o")),
                    ("@m", "Your seat reservation expired because the token was not verified " +
                        "within 48 hours. No verified money was held. You can join again if seats are left."));
            });
            foreach (int watcher in WishlistUserIdsForDeal(staleDealId))
                if (watcher != buyerId)
                    Notify(watcher, "A seat opened in a group deal on your wishlist. Join before it fills.",
                        "DealUpdate", staleDealId);
            Audit(null, "TokenSeatExpired", "Booking " + bookingId + " deal " + staleDealId);
        }
        return stale.Count;
    }

    // Unverified sign-ups expire after 72 hours, releasing the email and
    // CNIC they were squatting (M3). Verified/active money rows never go.
    public int ExpireUnverifiedUsers()
    {
        var ids = new List<int>();
        using (var c = Open())
        {
            using var cmd = c.CreateCommand();
            cmd.CommandText = @"SELECT UserId FROM Users WHERE IsEmailVerified=0
                AND Role<>'Admin' AND DateRegistered<@since
                AND NOT EXISTS (SELECT 1 FROM Bookings WHERE BuyerId=Users.UserId)";
            Add(cmd, "@since", DateTime.UtcNow.AddHours(-72).ToString("o"));
            using var r = cmd.ExecuteReader();
            while (r.Read()) ids.Add(I(r, 0));
        }
        foreach (int id in ids)
        {
            Execute("DELETE FROM OtpCodes WHERE UserId=@id", ("@id", id));
            Execute("DELETE FROM AuthAttempts WHERE UserId=@id", ("@id", id));
            Execute("DELETE FROM Sessions WHERE UserId=@id", ("@id", id));
            Execute("DELETE FROM Wishlist WHERE UserId=@id", ("@id", id));
            Execute("DELETE FROM FavouriteCars WHERE UserId=@id", ("@id", id));
            Execute("DELETE FROM SavedSearches WHERE UserId=@id", ("@id", id));
            Execute("DELETE FROM Notifications WHERE UserId=@id", ("@id", id));
            Execute("DELETE FROM Buyers WHERE BuyerId=@id", ("@id", id));
            Execute("DELETE FROM Users WHERE UserId=@id AND IsEmailVerified=0", ("@id", id));
        }
        return ids.Count;
    }

    // ---------- Cancellation requests after price lock (H5) ----------
    public int InsertCancellationRequest(int bookingId, int userId, string reason,
        string bankName, string accountTitle, string accountNumber)
    {
        // Pending check + insert in one write transaction: parallel
        // duplicates get a friendly error, never a unique-index 500.
        return InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT BookingId FROM Bookings WHERE BookingId=@id FOR UPDATE",
                ("@id", bookingId));
            if (Scalar(c, tx, @"SELECT COUNT(*) FROM CancellationRequests
                    WHERE BookingId=@b AND Status='Pending'",
                    ("@b", bookingId)) > 0)
                throw new InvalidOperationException(
                    "Your cancellation request is already waiting for Admin review.");
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO CancellationRequests(BookingId,UserId,Reason,
                    BankName,AccountTitle,AccountNumber,Status,CreatedDate)
                VALUES(@b,@u,@r,@bank,@title,@acct,'Pending',@d);";
            Add(cmd, "@b", bookingId); Add(cmd, "@u", userId);
            Add(cmd, "@r", InputGuard.Clean(reason, 500));
            Add(cmd, "@bank", InputGuard.Clean(bankName, 80));
            Add(cmd, "@title", InputGuard.Clean(accountTitle, 80));
            Add(cmd, "@acct", HashPepper.EncryptField((accountNumber ?? "").Trim()));
            Add(cmd, "@d", DateTime.UtcNow.ToString("o"));
            return InsertId(cmd);
        });
    }

    public bool HasPendingCancellationRequest(int bookingId)
        => ScalarLong("SELECT COUNT(*) FROM CancellationRequests WHERE BookingId=@b AND Status='Pending'",
            ("@b", bookingId)) > 0;

    public List<CancellationRow> ListCancellationRequests(int page = 1, int pageSize = 50)
    {
        var list = new List<CancellationRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT r.RequestId,r.BookingId,r.UserId,u.FullName,
                CONCAT(v.Make,' ',v.Model),COALESCE(r.Reason,''),r.Status,r.CreatedDate,
                COALESCE(r.ReviewNote,'') FROM CancellationRequests r
            JOIN Users u ON u.UserId=r.UserId JOIN Bookings b ON b.BookingId=r.BookingId
            JOIN GroupDeals d ON d.DealId=b.DealId JOIN Vehicles v ON v.VehicleId=d.VehicleId
            ORDER BY r.RequestId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@lim", Math.Clamp(pageSize, 1, 50));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new CancellationRow(I(r, 0), I(r, 1),
            I(r, 2), S(r, 3), S(r, 4), S(r, 5),
            S(r, 6), S(r, 7), S(r, 8)));
        return list;
    }

    public long CountCancellationRequests()
        => ScalarLong("SELECT COUNT(*) FROM CancellationRequests");

    // Admin approves: booking cancels and Held token goes to refund flow.
    // A completed pay-order stays completed in records (dealer terms);
    // only the token refund is created here, and the buyer is told so.
    // Atomic review: guarded Pending update + booking cancel/refund +
    // notification + audit commit together or roll back together.
    // A second (double) review can never pass the Status='Pending'
    // guard, so partial approve is impossible.
    public void ReviewCancellationRequest(int requestId, int adminId, bool approve, string note)
    {
        InTransaction((c, tx) =>
        {
            int bookingId, userId; string bank, title, account, status;
            using (var cmd = c.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"SELECT BookingId,UserId,COALESCE(BankName,''),
                    COALESCE(AccountTitle,''),COALESCE(AccountNumber,''),Status
                    FROM CancellationRequests WHERE RequestId=@id FOR UPDATE";
                Add(cmd, "@id", requestId);
                using var r = cmd.ExecuteReader();
                if (!r.Read())
                    throw new InvalidOperationException("Cancellation request not found.");
                bookingId = I(r, 0); userId = I(r, 1); bank = S(r, 2);
                title = S(r, 3); account = HashPepper.DecryptField(S(r, 4));
                status = S(r, 5);
            }
            int updated = Exec(c, tx, @"UPDATE CancellationRequests
                SET Status=@s,ReviewedBy=@a,ReviewNote=@n
                WHERE RequestId=@id AND Status='Pending'",
                ("@s", approve ? "Approved" : "Rejected"), ("@a", adminId),
                ("@n", InputGuard.Clean(note, 500)), ("@id", requestId));
            if (updated == 0)
                throw new InvalidOperationException(
                    "This request is already " + status + ".");
            if (approve)
            {
                int refundId = CancelBookingWithRefundTx(
                    c, tx, bookingId, bank, title, account, force: true);
                NotifyTx(c, tx, userId,
                    "Admin approved your cancellation request. " +
                    (refundId > 0
                        ? "Token refund request #" + refundId + " is Requested (not paid yet)."
                        : "No verified token money was held.") +
                    " Any completed pay-order follows dealer terms; contact support.",
                    "Payment", null, bookingId);
            }
            else
                NotifyTx(c, tx, userId,
                    "Admin rejected your cancellation request. Your booking stays active. " +
                    "Contact support if you need help.",
                    "Info", null, bookingId);
            AuditTx(c, tx, adminId,
                approve ? "CancellationApproved" : "CancellationRejected",
                "Request " + requestId + " booking " + bookingId);
        });
    }

    // Notification/audit inserts inside a caller's transaction.
    internal void NotifyTx(MySqlConnection c, MySqlTransaction tx, int userId,
        string message, string type, int? dealId = null, int? bookingId = null)
        => Exec(c, tx,
            "INSERT INTO Notifications(UserId,Message,Type,SentDate,IsRead,RelatedDealId,RelatedBookingId) VALUES(@id,@m,@t,@d,0,@deal,@book)",
            ("@id", userId), ("@m", message), ("@t", type),
            ("@d", DateTime.UtcNow.ToString("o")),
            ("@deal", dealId), ("@book", bookingId));

    internal void AuditTx(MySqlConnection c, MySqlTransaction tx,
        int? actorUserId, string action, string details)
    {
        var (ipHash, userAgent) = AuditContext.Get();
        Exec(c, tx, @"INSERT INTO AuditLog(ActorUserId,Action,Details,CreatedDate,IpHash,UserAgent)
            VALUES(@a,@act,@d,@date,@ip,@ua)",
            ("@a", actorUserId), ("@act", action),
            ("@d", InputGuard.Clean(details, 500)),
            ("@date", DateTime.UtcNow.ToString("o")),
            ("@ip", ipHash ?? ""), ("@ua", userAgent ?? ""));
    }

    // ---------- Refund re-request after rejection (M2) ----------
    // Booking is Cancelled, token is Held again, last refund Rejected:
    // buyer can ask again with bank details instead of money being stuck.
    public int ReRequestRefund(int bookingId, int userId, string bankName,
        string accountTitle, string accountNumber)
    {
        return InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT BookingId FROM Bookings WHERE BookingId=@id FOR UPDATE",
                ("@id", bookingId));
            long ok = Scalar(c, tx, @"SELECT COUNT(*) FROM Bookings b
                JOIN Tokens t ON t.BookingId=b.BookingId
                WHERE b.BookingId=@b AND b.BuyerId=@u AND b.Status='Cancelled'
                  AND t.Status='Held'
                  AND NOT EXISTS (SELECT 1 FROM RefundRequests
                      WHERE BookingId=@b AND Status IN ('Requested','Approved'))",
                ("@b", bookingId), ("@u", userId));
            if (ok == 0)
                throw new InvalidOperationException(
                    "Refund cannot be requested again for this booking. " +
                    "It needs a cancelled booking with Held token and no open refund.");
            Exec(c, tx, "UPDATE Tokens SET Status='RefundRequested' WHERE BookingId=@b",
                ("@b", bookingId));
            using var ins = c.CreateCommand(); ins.Transaction = tx;
            ins.CommandText = @"INSERT INTO RefundRequests(BookingId,UserId,Reason,Status,
                    RequestedDate,BankName,AccountTitle,AccountNumber)
                VALUES(@b,@u,'Buyer re-requested refund after rejection','Requested',@d,@bank,@title,@acct);";
            Add(ins, "@b", bookingId); Add(ins, "@u", userId);
            Add(ins, "@d", DateTime.UtcNow.ToString("o"));
            Add(ins, "@bank", InputGuard.Clean(bankName, 80));
            Add(ins, "@title", InputGuard.Clean(accountTitle, 80));
            Add(ins, "@acct", HashPepper.EncryptField((accountNumber ?? "").Trim()));
            return InsertId(ins);
        });
    }

    // ---------- Counts for X-Total-Count headers (P-High-1) ----------
    public long CountDeals(string search)
        => ScalarLong(@"SELECT COUNT(*) FROM GroupDeals d JOIN Vehicles v ON v.VehicleId=d.VehicleId
            WHERE (@q='' OR CONCAT(v.Make,' ',v.Model) LIKE CONCAT('%',@q,'%'))",
            ("@q", (search ?? "").Replace("%", "").Replace("_", "")));
    public long CountQuotes(int? dealId)
        => ScalarLong("SELECT COUNT(*) FROM Quotes WHERE (@d IS NULL OR DealId=@d)", ("@d", dealId));
    public long CountDealerApplications(int? userId)
        => ScalarLong("SELECT COUNT(*) FROM DealerApplications WHERE (@u IS NULL OR UserId=@u)", ("@u", userId));
    public long CountRefunds(int? userId)
        => ScalarLong("SELECT COUNT(*) FROM RefundRequests WHERE (@u IS NULL OR UserId=@u)", ("@u", userId));
    public long CountPaymentProofs(int? userId)
        => ScalarLong("SELECT COUNT(*) FROM PaymentProofs WHERE (@u IS NULL OR UserId=@u)", ("@u", userId));
    public long CountTickets(int? userId)
        => ScalarLong("SELECT COUNT(*) FROM SupportTickets WHERE (@u IS NULL OR UserId=@u)", ("@u", userId));

    public List<DealRow> ListDealsForCar(int vehicleId, int page = 1, int pageSize = 50,
        int wishUserId = 0)
    {
        var list = new List<DealRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = DealSelect + " WHERE d.VehicleId=@v ORDER BY d.DealId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@v", vehicleId); Add(cmd, "@wishUser", wishUserId);
        Add(cmd, "@lim", Math.Clamp(pageSize, 1, 50));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadDeal(r));
        return list;
    }
}
