using AutoNexaBackend.Services;
using MySqlConnector;

namespace AutoNexaBackend.Data;

// v4 database methods (partial class: same DatabaseHelper, second file so
// each file stays readable for viva). Money verification lives here and
// always runs in ONE transaction with audit + notification rows.
public partial class DatabaseHelper
{
    // ---------- Cars: edit / deactivate / pictures ----------
    public void UpdateCar(int id, string make, string model, int year, decimal price,
        string colour, string type, string variant, string transmission, int engineCc,
        decimal discount, int deliveryDays, int mileageKm, string condition,
        string inspectionStatus, string fuelType, int seats, string city,
        string priceSource, string priceDate, string features, string conditionNotes)
    {
        make = InputGuard.Clean(make, 40); model = InputGuard.Clean(model, 60);
        colour = InputGuard.Clean(colour, 40); variant = InputGuard.Clean(variant, 60);
        city = InputGuard.Clean(city, 60); priceSource = InputGuard.Clean(priceSource, 200);
        features = InputGuard.Clean(features, 1000);
        conditionNotes = InputGuard.Clean(conditionNotes, 1000);
        InTransaction((c, tx) =>
        {
            Exec(c, tx, @"UPDATE Vehicles SET Make=@mk,Model=@md,Year=@y,BasePrice=@p,Colour=@col,
                VehicleType=@t,FuelType=@fuel,Seats=@seats,City=@city,PriceSource=@src,PriceDate=@pdate,
                Features=@feat,ConditionNotes=@notes,UpdatedDate=@upd WHERE VehicleId=@id",
                ("@mk", make), ("@md", model), ("@y", year), ("@p", (long)Math.Round(price)),
                ("@col", colour), ("@t", type), ("@fuel", fuelType), ("@seats", seats),
                ("@city", city ?? ""), ("@src", priceSource ?? ""), ("@pdate", priceDate ?? ""),
                ("@feat", features ?? ""), ("@notes", conditionNotes ?? ""),
                ("@upd", DateTime.UtcNow.ToString("o")), ("@id", id));
            Exec(c, tx, @"INSERT INTO NewCars(VehicleId,Variant,Transmission,EngineCapacityCc,GroupDiscountPercent,EstimatedDeliveryDays)
                VALUES(@id,@v,@tr,@cc,@d,@days) ON DUPLICATE KEY UPDATE
                Variant=VALUES(Variant),Transmission=VALUES(Transmission),
                EngineCapacityCc=VALUES(EngineCapacityCc),
                GroupDiscountPercent=VALUES(GroupDiscountPercent),
                EstimatedDeliveryDays=VALUES(EstimatedDeliveryDays)",
                ("@id", id), ("@v", variant), ("@tr", transmission), ("@cc", engineCc),
                ("@d", (double)discount), ("@days", deliveryDays));
            if (type == "Used")
                Exec(c, tx, @"INSERT INTO UsedCars(VehicleId,MileageKm,`Condition`,InspectionStatus)
                    VALUES(@id,@km,@cond,@insp) ON DUPLICATE KEY UPDATE
                    MileageKm=VALUES(MileageKm),`Condition`=VALUES(`Condition`),
                    InspectionStatus=VALUES(InspectionStatus)",
                    ("@id", id), ("@km", mileageKm), ("@cond", condition), ("@insp", inspectionStatus));
        });
    }

    // Dealer's own cars only (pending, approved and rejected).
    public List<CarRow> ListDealerCars(int ownerUserId, int page = 1, int pageSize = 50)
    {
        var list = new List<CarRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = CarSelect + " WHERE v.OwnerUserId=@owner ORDER BY v.VehicleId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@owner", ownerUserId); Add(cmd, "@favUser", ownerUserId);
        Add(cmd, "@lim", Math.Clamp(pageSize, 1, 50));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadCar(r));
        return list;
    }

    // Admin approval gate for dealer cars. Approved = visible catalogue.
    public void SetCarApproval(int id, string status, bool available)
        => Execute("UPDATE Vehicles SET ApprovalStatus=@s,IsAvailable=@a,UpdatedDate=@d WHERE VehicleId=@id",
            ("@s", status), ("@a", available ? 1 : 0),
            ("@d", DateTime.UtcNow.ToString("o")), ("@id", id));

    public void SetCarAvailable(int id, bool available)
        => Execute("UPDATE Vehicles SET IsAvailable=@a,UpdatedDate=@d WHERE VehicleId=@id",
            ("@a", available ? 1 : 0), ("@d", DateTime.UtcNow.ToString("o")), ("@id", id));

    public int InsertCarImage(int vehicleId, string fileName, string contentType,
        int sizeBytes, string storedPath, string fileHash = null)
    {
        return InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT VehicleId FROM Vehicles WHERE VehicleId=@id FOR UPDATE",
                ("@id", vehicleId));
            long count = Scalar(c, tx, "SELECT COUNT(*) FROM CarImages WHERE VehicleId=@id", ("@id", vehicleId));
            if (count >= 10) throw new InvalidOperationException("Maximum 10 pictures per car.");
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO CarImages(VehicleId,FileName,ContentType,SizeBytes,StoredPath,SortOrder,IsMain,UploadedDate,FileHash)
                VALUES(@v,@f,@ct,@size,@path,@ord,@main,@d,@hash);";
            Add(cmd, "@v", vehicleId); Add(cmd, "@f", InputGuard.Clean(fileName, 120));
            Add(cmd, "@ct", contentType); Add(cmd, "@hash", fileHash ?? "");
            Add(cmd, "@size", sizeBytes); Add(cmd, "@path", storedPath);
            Add(cmd, "@ord", (int)count); Add(cmd, "@main", count == 0 ? 1 : 0);
            Add(cmd, "@d", DateTime.UtcNow.ToString("o"));
            return InsertId(cmd);
        });
    }

    public List<CarImageRow> ListCarImages(int vehicleId)
    {
        var list = new List<CarImageRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT ImageId,VehicleId,FileName,ContentType,SizeBytes,StoredPath,SortOrder,IsMain,UploadedDate
            FROM CarImages WHERE VehicleId=@id ORDER BY IsMain DESC,SortOrder,ImageId";
        Add(cmd, "@id", vehicleId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new CarImageRow(I(r, 0), I(r, 1), S(r, 2),
            S(r, 3), I(r, 4), S(r, 5), I(r, 6), I(r, 7) == 1, S(r, 8)));
        return list;
    }

    public CarImageRow GetCarImage(int imageId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT ImageId,VehicleId,FileName,ContentType,SizeBytes,StoredPath,SortOrder,IsMain,UploadedDate
            FROM CarImages WHERE ImageId=@id";
        Add(cmd, "@id", imageId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? new CarImageRow(I(r, 0), I(r, 1), S(r, 2),
            S(r, 3), I(r, 4), S(r, 5), I(r, 6), I(r, 7) == 1, S(r, 8)) : null;
    }

    public string DeleteCarImage(int imageId)
    {
        var image = GetCarImage(imageId);
        if (image == null) return null;
        InTransaction((c, tx) =>
        {
            Exec(c, tx, "DELETE FROM CarImages WHERE ImageId=@id", ("@id", imageId));
            if (image.IsMain)
                // MySQL cannot UPDATE from a subquery on the same
                // table; join a derived table instead.
                Exec(c, tx, @"UPDATE CarImages ci
                    JOIN (SELECT ImageId FROM CarImages WHERE VehicleId=@v
                          ORDER BY SortOrder,ImageId LIMIT 1) nxt
                      ON nxt.ImageId = ci.ImageId
                    SET ci.IsMain=1",
                    ("@v", image.VehicleId));
        });
        return image.StoredPath;
    }

    public bool SetMainCarImage(int imageId)
    {
        var image = GetCarImage(imageId);
        if (image == null) return false;
        InTransaction((c, tx) =>
        {
            Exec(c, tx, "UPDATE CarImages SET IsMain=0 WHERE VehicleId=@v", ("@v", image.VehicleId));
            Exec(c, tx, "UPDATE CarImages SET IsMain=1 WHERE ImageId=@id", ("@id", imageId));
        });
        return true;
    }

    // ---------- Money verification: proof -> held -> receipt ----------
    // Returns receipt number when verified, "" when rejected.
    public string ReviewPaymentProof(int proofId, int adminId, bool verified, string note)
    {
        return InTransaction((c, tx) =>
        {
            int bookingId, userId; string purpose, status, fileHash; int? paymentId;
            long expectedAmount;
            using (var cmd = c.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "SELECT BookingId,UserId,COALESCE(Purpose,'Token'),Status,PaymentId,COALESCE(FileHash,''),COALESCE(ExpectedAmount,0) FROM PaymentProofs WHERE ProofId=@id FOR UPDATE";
                Add(cmd, "@id", proofId);
                using var r = cmd.ExecuteReader();
                if (!r.Read()) throw new InvalidOperationException("Payment proof not found.");
                bookingId = I(r, 0); userId = I(r, 1); purpose = S(r, 2);
                status = S(r, 3); paymentId = r.IsDBNull(4) ? null : I(r, 4);
                fileHash = S(r, 5); expectedAmount = L(r, 6);
            }
            if (verified && fileHash != "" && Scalar(c, tx,
                    @"SELECT COUNT(*) FROM PaymentProofs WHERE FileHash=@h
                        AND Status='Verified' AND BookingId<>@b",
                    ("@h", fileHash), ("@b", bookingId)) > 0)
                throw new InvalidOperationException(
                    "This exact proof file was already verified for another booking. " +
                    "Duplicate proof cannot verify money again.");
            if (status != "Pending")
                throw new InvalidOperationException("This proof is already " + status + ".");
            string bookingStatus = Convert.ToString(ScalarText(c, tx,
                "SELECT Status FROM Bookings WHERE BookingId=@id", ("@id", bookingId)) ?? "");
            if (bookingStatus == "Cancelled" || bookingStatus == "")
                throw new InvalidOperationException("Booking is cancelled. Proof cannot be verified.");
            Exec(c, tx, @"UPDATE PaymentProofs SET Status=@s,AdminNote=@n,ReviewedBy=@a,ReviewedDate=@d
                WHERE ProofId=@id",
                ("@s", verified ? "Verified" : "Rejected"), ("@n", note ?? ""), ("@a", adminId),
                ("@d", DateTime.UtcNow.ToString("o")), ("@id", proofId));
            string receiptNo = "";
            if (verified)
            {
                // Proof is bound to ONE payment at upload (H4). Legacy
                // unbound proofs may bind only when exactly one pending
                // payment of this purpose exists.
                long payId = paymentId ?? 0;
                if (payId == 0)
                {
                    long pendingCount = Scalar(c, tx,
                        @"SELECT COUNT(*) FROM Payments WHERE BookingId=@b AND PaymentType=@t
                            AND Status='PendingVerification'",
                        ("@b", bookingId), ("@t", purpose == "PayOrder" ? "PayOrder" : "Token"));
                    if (pendingCount != 1)
                        throw new InvalidOperationException(
                            "Proof is not bound to one pending payment. Ask buyer to upload proof again.");
                    payId = Scalar(c, tx,
                        @"SELECT PaymentId FROM Payments WHERE BookingId=@b AND PaymentType=@t
                            AND Status='PendingVerification'",
                        ("@b", bookingId), ("@t", purpose == "PayOrder" ? "PayOrder" : "Token"));
                }
                string payState = Convert.ToString(ScalarText(c, tx,
                    @"SELECT CONCAT(Status,'|',PaymentType,'|',BookingId) FROM Payments WHERE PaymentId=@id",
                    ("@id", payId)) ?? "");
                var payParts = payState.Split('|');
                if (payParts.Length != 3 || payParts[0] != "PendingVerification" ||
                    payParts[1] != (purpose == "PayOrder" ? "PayOrder" : "Token") ||
                    payParts[2] != bookingId.ToString())
                    throw new InvalidOperationException("Bound payment is not pending for this booking.");
                long amount = Scalar(c, tx, "SELECT Amount FROM Payments WHERE PaymentId=@id", ("@id", payId));
                // Server-computed expected amount must match exactly.
                long expected = expectedAmount > 0 ? expectedAmount
                    : purpose == "PayOrder"
                        ? Scalar(c, tx, @"SELECT COALESCE((SELECT d.NegotiatedPrice FROM Bookings b
                              JOIN GroupDeals d ON d.DealId=b.DealId WHERE b.BookingId=@b),0) -
                            COALESCE((SELECT Amount FROM Tokens WHERE BookingId=@b AND Status='Held'),0)",
                            ("@b", bookingId))
                        : Scalar(c, tx, "SELECT COALESCE((SELECT Amount FROM Tokens WHERE BookingId=@b),0)",
                            ("@b", bookingId));
                if (expected <= 0 || amount != expected)
                    throw new InvalidOperationException(
                        "Payment amount PKR " + amount.ToString("N0") +
                        " does not match expected PKR " + expected.ToString("N0") +
                        ". Proof cannot verify this payment.");
                // Random receipt suffix (L2): number alone was predictable.
                const string alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
                string suffix = new string(Enumerable.Range(0, 4).Select(_ =>
                    alphabet[System.Security.Cryptography.RandomNumberGenerator.GetInt32(alphabet.Length)]).ToArray());
                receiptNo = "RCP-" + DateTime.UtcNow.Year + "-" + payId.ToString("0000") + "-" + suffix;
                Exec(c, tx, @"UPDATE Payments SET Status='Completed',PaymentDate=@d,ReceiptNumber=@r,
                    ReceivedBy='Verified by Admin',VerifiedBy=@a,VerifiedDate=@d WHERE PaymentId=@id",
                    ("@d", DateTime.UtcNow.ToString("o")), ("@r", receiptNo), ("@a", adminId), ("@id", payId));
                string buyerName = Convert.ToString(ScalarText(c, tx,
                    "SELECT FullName FROM Users WHERE UserId=@id", ("@id", userId)) ?? "");
                Exec(c, tx, @"INSERT IGNORE INTO Receipts(PaymentId,ReceiptNumber,IssuedDate,Amount,IssuedTo)
                    VALUES(@p,@r,@d,@a,@to)",
                    ("@p", payId), ("@r", receiptNo), ("@d", DateTime.UtcNow.ToString("o")),
                    ("@a", amount), ("@to", buyerName));
                if (purpose == "PayOrder")
                    Exec(c, tx, "UPDATE Bookings SET Status='Confirmed',DeliveryStage='PayOrder',UpdatedDate=@d WHERE BookingId=@id",
                        ("@d", DateTime.UtcNow.ToString("o")), ("@id", bookingId));
                else
                {
                    Exec(c, tx, "UPDATE Tokens SET Status='Held',PaymentDate=@d WHERE BookingId=@id AND Status='TokenPending'",
                        ("@d", DateTime.UtcNow.ToString("o")), ("@id", bookingId));
                    Exec(c, tx, "UPDATE Bookings SET Status='TokenPaid',UpdatedDate=@d WHERE BookingId=@id",
                        ("@d", DateTime.UtcNow.ToString("o")), ("@id", bookingId));
                }
            }
            if (verified)
                Exec(c, tx, @"UPDATE PaymentProofs SET Status='Rejected',
                        AdminNote='Payment already verified with another proof'
                    WHERE BookingId=@b AND Purpose=@p AND Status='Pending' AND ProofId<>@id",
                    ("@b", bookingId), ("@p", purpose), ("@id", proofId));
            Exec(c, tx, @"INSERT INTO AuditLog(ActorUserId,Action,Details,CreatedDate)
                VALUES(@a,@act,@det,@d)",
                ("@a", adminId), ("@act", verified ? "PaymentProofVerified" : "PaymentProofRejected"),
                ("@det", "Proof " + proofId + " booking " + bookingId + " " + purpose +
                    (receiptNo == "" ? "" : " receipt " + receiptNo)),
                ("@d", DateTime.UtcNow.ToString("o")));
            Exec(c, tx, @"INSERT INTO Notifications(UserId,Message,Type,SentDate,IsRead,RelatedBookingId)
                VALUES(@u,@m,'Payment',@d,0,@b)",
                ("@u", userId), ("@b", bookingId), ("@d", DateTime.UtcNow.ToString("o")),
                ("@m", verified
                    ? "Your " + purpose + " payment proof is verified. " +
                      (purpose == "PayOrder" ? "Booking confirmed." : "Token is now Held (refundable).") +
                      " Receipt " + receiptNo + "."
                    : "Your " + purpose + " payment proof was rejected. " +
                      "No money is marked paid. Please upload a clear correct proof or contact support."));
            return receiptNo;
        });
    }

    internal static object ScalarText(MySqlConnection c, MySqlTransaction tx, string sql,
        params (string, object?)[] p)
    {
        using var cmd = c.CreateCommand(); cmd.Transaction = tx; cmd.CommandText = sql;
        foreach (var (n, v) in p) Add(cmd, n, v);
        return cmd.ExecuteScalar();
    }

    public List<PaymentRow> ListPendingPayments(int page = 1, int pageSize = 50)
    {
        var list = new List<PaymentRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT PaymentId,BookingId,Amount,COALESCE(PaymentDate,''),Status,PaymentType,
            COALESCE(ReceiptNumber,''),COALESCE(PayOrderNumber,''),COALESCE(BankName,'')
            FROM Payments WHERE Status='PendingVerification' ORDER BY PaymentId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@lim", Math.Clamp(pageSize, 1, 50));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new PaymentRow(I(r, 0), I(r, 1), (decimal)D(r, 2),
            S(r, 3), S(r, 4), S(r, 5), S(r, 6), S(r, 7), S(r, 8)));
        return list;
    }

    // ---------- Refund state machine ----------
    public void ProcessRefund(int refundId, int adminId, string nextStatus, string note)
    {
        InTransaction((c, tx) =>
        {
            string current; int bookingId, userId; string account;
            using (var cmd = c.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "SELECT Status,BookingId,UserId,COALESCE(AccountNumber,'') FROM RefundRequests WHERE RefundId=@id FOR UPDATE";
                Add(cmd, "@id", refundId);
                using var r = cmd.ExecuteReader();
                if (!r.Read()) throw new InvalidOperationException("Refund request not found.");
                current = S(r, 0); bookingId = I(r, 1); userId = I(r, 2);
                account = S(r, 3);
            }
            bool allowed = (current, nextStatus) switch
            {
                ("Requested", "Approved") => true,
                ("Requested", "Rejected") => true,
                ("Approved", "Paid") => true,
                _ => false
            };
            if (!allowed)
                throw new InvalidOperationException("Refund cannot go from " + current + " to " + nextStatus +
                    ". Correct flow: Requested -> Approved -> Paid (or Requested -> Rejected).");
            if (nextStatus == "Paid" && string.IsNullOrWhiteSpace(account))
                throw new InvalidOperationException("Buyer bank account details are missing. Ask buyer to add them in Bookings first.");
            Exec(c, tx, "UPDATE RefundRequests SET Status=@s,AdminNote=@n,ProcessedDate=@d WHERE RefundId=@id",
                ("@s", nextStatus), ("@n", note ?? ""), ("@d", DateTime.UtcNow.ToString("o")), ("@id", refundId));
            string tokenStatus = nextStatus switch
            {
                "Approved" => "RefundApproved", "Paid" => "Refunded", _ => "Held"
            };
            Exec(c, tx, "UPDATE Tokens SET Status=@s,RefundDate=CASE WHEN @s='Refunded' THEN @d ELSE RefundDate END WHERE BookingId=@id",
                ("@s", tokenStatus), ("@d", DateTime.UtcNow.ToString("o")), ("@id", bookingId));
            if (nextStatus == "Paid")
                Exec(c, tx, "UPDATE Payments SET Status='Refunded' WHERE BookingId=@id AND PaymentType='Token' AND Status='Completed'",
                    ("@id", bookingId));
            Exec(c, tx, "INSERT INTO AuditLog(ActorUserId,Action,Details,CreatedDate) VALUES(@a,@act,@det,@d)",
                ("@a", adminId), ("@act", "Refund" + nextStatus),
                ("@det", "Refund " + refundId + " booking " + bookingId), ("@d", DateTime.UtcNow.ToString("o")));
            Exec(c, tx, @"INSERT INTO Notifications(UserId,Message,Type,SentDate,IsRead,RelatedBookingId)
                VALUES(@u,@m,'Payment',@d,0,@b)",
                ("@u", userId), ("@b", bookingId), ("@d", DateTime.UtcNow.ToString("o")),
                ("@m", "Refund request #" + refundId + " status: " + nextStatus +
                    (nextStatus == "Paid" ? ". Token money has been returned to your bank account."
                     : nextStatus == "Rejected" ? ". Your token is Held again. You can request the refund again from Bookings with correct bank details."
                     : ".")));
        });
    }

    public bool SetRefundBankDetails(int refundId, int userId, string bank, string title, string account)
        => Execute(@"UPDATE RefundRequests SET BankName=@bank,AccountTitle=@title,AccountNumber=@acct
            WHERE RefundId=@id AND UserId=@u AND Status IN ('Requested','Approved')",
            ("@bank", InputGuard.Clean(bank, 80)), ("@title", InputGuard.Clean(title, 80)),
            ("@acct", HashPepper.EncryptField((account ?? "").Trim())),
            ("@id", refundId), ("@u", userId)) > 0;

    public string RefundAccountForAdmin(int refundId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(AccountNumber,'') FROM RefundRequests WHERE RefundId=@id";
        Add(cmd, "@id", refundId);
        return HashPepper.DecryptField(Convert.ToString(cmd.ExecuteScalar() ?? ""));
    }

    // ---------- Dealer documents ----------
    public int InsertDealerDocument(int? applicationId, int userId, string fileName,
        string contentType, int sizeBytes, string storedPath, string fileHash = null)
    {
        return InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT UserId FROM Users WHERE UserId=@u FOR UPDATE", ("@u", userId));
            if (Scalar(c, tx, "SELECT COUNT(*) FROM DealerDocuments WHERE UserId=@u",
                    ("@u", userId)) >= 20)
                throw new InvalidOperationException("Dealer document limit reached (20). Contact Admin.");
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO DealerDocuments(ApplicationId,UserId,FileName,ContentType,SizeBytes,StoredPath,Status,UploadedDate,FileHash)
                VALUES(@app,@u,@f,@ct,@size,@path,'Pending',@d,@hash);";
            Add(cmd, "@app", applicationId); Add(cmd, "@u", userId);
            Add(cmd, "@f", InputGuard.Clean(fileName, 120)); Add(cmd, "@hash", fileHash ?? "");
            Add(cmd, "@ct", contentType); Add(cmd, "@size", sizeBytes); Add(cmd, "@path", storedPath);
            Add(cmd, "@d", DateTime.UtcNow.ToString("o"));
            return InsertId(cmd);
        });
    }

    public List<DealerDocumentRow> ListDealerDocuments(int? userId, int page = 1, int pageSize = 50)
    {
        var list = new List<DealerDocumentRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT DocumentId,COALESCE(ApplicationId,0),UserId,FileName,ContentType,SizeBytes,StoredPath,Status,UploadedDate
            FROM DealerDocuments WHERE (@u IS NULL OR UserId=@u)
            ORDER BY DocumentId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@u", userId); Add(cmd, "@lim", Math.Clamp(pageSize, 1, 50));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new DealerDocumentRow(I(r, 0), I(r, 1), I(r, 2),
            S(r, 3), S(r, 4), I(r, 5), S(r, 6), S(r, 7), S(r, 8)));
        return list;
    }

    public DealerDocumentRow GetDealerDocument(int documentId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT DocumentId,COALESCE(ApplicationId,0),UserId,FileName,ContentType,SizeBytes,StoredPath,Status,UploadedDate
            FROM DealerDocuments WHERE DocumentId=@id";
        Add(cmd, "@id", documentId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? new DealerDocumentRow(I(r, 0), I(r, 1), I(r, 2),
            S(r, 3), S(r, 4), I(r, 5), S(r, 6), S(r, 7), S(r, 8)) : null;
    }

    // ---------- Saved search + favourite cars ----------
    public int InsertSavedSearch(int userId, string name, string query, string filtersJson)
    {
        return InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT UserId FROM Users WHERE UserId=@u FOR UPDATE", ("@u", userId));
            if (Scalar(c, tx, "SELECT COUNT(*) FROM SavedSearches WHERE UserId=@u",
                    ("@u", userId)) >= 20)
                throw new InvalidOperationException(
                    "Saved search limit reached (20). Delete an old search first.");
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO SavedSearches(UserId,Name,QueryText,FiltersJson,CreatedDate)
                VALUES(@u,@n,@q,@f,@d);";
            Add(cmd, "@u", userId); Add(cmd, "@n", InputGuard.Clean(name, 60));
            Add(cmd, "@q", InputGuard.Clean(query, 500));
            Add(cmd, "@f", (filtersJson ?? "{}").Length > 2000 ? "{}" : filtersJson);
            Add(cmd, "@d", DateTime.UtcNow.ToString("o"));
            return InsertId(cmd);
        });
    }
    public List<SavedSearchRow> ListSavedSearches(int userId)
    {
        var list = new List<SavedSearchRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT SearchId,UserId,Name,COALESCE(QueryText,''),COALESCE(FiltersJson,'{}'),CreatedDate FROM SavedSearches WHERE UserId=@u ORDER BY SearchId DESC LIMIT 50";
        Add(cmd, "@u", userId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new SavedSearchRow(I(r, 0), I(r, 1), S(r, 2),
            S(r, 3), S(r, 4), S(r, 5)));
        return list;
    }
    public bool DeleteSavedSearch(int searchId, int userId)
        => Execute("DELETE FROM SavedSearches WHERE SearchId=@id AND UserId=@u",
            ("@id", searchId), ("@u", userId)) > 0;
    public void AddFavouriteCar(int userId, int vehicleId)
    {
        InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT UserId FROM Users WHERE UserId=@u FOR UPDATE", ("@u", userId));
            bool exists = Scalar(c, tx,
                "SELECT COUNT(*) FROM FavouriteCars WHERE UserId=@u AND VehicleId=@v",
                ("@u", userId), ("@v", vehicleId)) > 0;
            if (!exists && Scalar(c, tx,
                    "SELECT COUNT(*) FROM FavouriteCars WHERE UserId=@u", ("@u", userId)) >= 200)
                throw new InvalidOperationException("Favourite limit reached (200 cars).");
            Exec(c, tx, "INSERT IGNORE INTO FavouriteCars(UserId,VehicleId,CreatedDate) VALUES(@u,@v,@d)",
                ("@u", userId), ("@v", vehicleId), ("@d", DateTime.UtcNow.ToString("o")));
        });
    }
    public void RemoveFavouriteCar(int userId, int vehicleId)
        => Execute("DELETE FROM FavouriteCars WHERE UserId=@u AND VehicleId=@v",
            ("@u", userId), ("@v", vehicleId));
    public List<CarRow> ListFavouriteCars(int userId)
    {
        var list = new List<CarRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = CarSelect + @" JOIN FavouriteCars f ON f.VehicleId=v.VehicleId
            WHERE f.UserId=@u AND v.IsAvailable=1 AND COALESCE(v.ApprovalStatus,'Approved')='Approved'
            ORDER BY f.CreatedDate DESC LIMIT 50";
        Add(cmd, "@u", userId); Add(cmd, "@favUser", userId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadCar(r));
        return list;
    }
    public List<int> FavouriteCarIds(int userId)
    {
        var list = new List<int>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT f.VehicleId FROM FavouriteCars f JOIN Vehicles v ON v.VehicleId=f.VehicleId
            WHERE f.UserId=@u AND v.IsAvailable=1 AND COALESCE(v.ApprovalStatus,'Approved')='Approved' LIMIT 200";
        Add(cmd, "@u", userId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(I(r, 0));
        return list;
    }
    public List<int> WishlistDealIds(int userId)
    {
        var list = new List<int>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT DealId FROM Wishlist WHERE UserId=@u LIMIT 200";
        Add(cmd, "@u", userId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(I(r, 0));
        return list;
    }

    // ---------- Quotes edit/withdraw, dealer bookings (masked) ----------
    public bool UpdateQuote(int quoteId, int dealerId, decimal price, decimal discount,
        int deliveryDays, string notes, string validUntil)
        => Execute(@"UPDATE Quotes SET QuotedPrice=@p,DiscountPercent=@d,DeliveryDays=@days,Notes=@n,ValidUntil=@v
            WHERE QuoteId=@id AND DealerId=@dealer AND Status='Pending'",
            ("@p", (long)Math.Round(price)), ("@d", (double)discount), ("@days", deliveryDays),
            ("@n", InputGuard.Clean(notes, 500)), ("@v", validUntil), ("@id", quoteId), ("@dealer", dealerId)) > 0;
    public bool WithdrawQuote(int quoteId, int dealerId)
        => Execute("UPDATE Quotes SET Status='Withdrawn' WHERE QuoteId=@id AND DealerId=@dealer AND Status='Pending'",
            ("@id", quoteId), ("@dealer", dealerId)) > 0;

    public List<(int BookingId, string BuyerFirstName, string CarName, string Status,
        string TokenStatus, string DeliveryStage)> DealerBookings(int dealerId, int page = 1, int pageSize = 50)
    {
        var list = new List<(int, string, string, string, string, string)>();
        using var c = Open(); using var cmd = c.CreateCommand();
        // Privacy: dealer sees first name + stage only. No phone, no CNIC.
        cmd.CommandText = @"SELECT b.BookingId,u.FullName,CONCAT(v.Make,' ',v.Model),b.Status,
            COALESCE(t.Status,''),b.DeliveryStage FROM Bookings b
            JOIN Users u ON u.UserId=b.BuyerId JOIN GroupDeals d ON d.DealId=b.DealId
            JOIN Vehicles v ON v.VehicleId=d.VehicleId LEFT JOIN Tokens t ON t.BookingId=b.BookingId
            WHERE d.DealerId=@dealer AND b.Status<>'Cancelled' ORDER BY b.BookingId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@dealer", dealerId);
        Add(cmd, "@lim", Math.Clamp(pageSize, 1, 50));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 50));
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            string first = (S(r, 1) ?? "").Trim().Split(' ')[0];
            list.Add((I(r, 0), first, S(r, 2), S(r, 3), S(r, 4), S(r, 5)));
        }
        return list;
    }

    // ---------- Reminders (scheduler + Admin button share this) ----------
    // Pages through ALL deals/bookings (L7: the old first-50 scan silently
    // stopped expiry/refunds beyond 50 rows) and runs the expiry jobs.
    public int RunReminders()
    {
        int sent = 0;
        ExpireStaleTokenPending();
        ExpireUnverifiedUsers();
        // Auto-reject stale pending proofs older than 30 days (M8 queue).
        Execute(@"UPDATE PaymentProofs SET Status='Rejected',
                AdminNote='Proof expired after 30 days without verification'
            WHERE Status='Pending' AND UploadedDate<@since",
            ("@since", DateTime.UtcNow.AddDays(-30).ToString("o")));
        var allDeals = new List<DealRow>();
        for (int page = 1; ; page++)
        {
            var batch = ListDeals(null, null, page, 50);
            allDeals.AddRange(batch.Where(d => d.Status == "Open"));
            if (batch.Count < 50) break;
        }
        {
            foreach (var deal in allDeals)
            {
                bool closingSoon = DateTime.TryParse(deal.DeadlineDate, out var dl)
                    && dl.Date >= DateTime.UtcNow.Date && (dl.Date - DateTime.UtcNow.Date).Days <= 3;
                bool almostFull = deal.TargetGroupSize > 0
                    && deal.JoinedCount >= Math.Ceiling(deal.TargetGroupSize * 0.8)
                    && deal.JoinedCount < deal.TargetGroupSize;
                bool expired = DateTime.TryParse(deal.DeadlineDate, out var ex) && ex.Date < DateTime.UtcNow.Date;
                if (expired)
                {
                    CancelDealWithRefunds(deal.DealId);
                    Audit(null, "DealExpiredAutoCancelled", "Deal " + deal.DealId + " deadline passed");
                    continue;
                }
                if (!closingSoon && !almostFull) continue;
                string message = closingSoon
                    ? "Reminder: " + deal.CarName + " group deal closes on " + deal.DeadlineDate +
                      ". " + deal.JoinedCount + " of " + deal.TargetGroupSize + " joined."
                    : "Almost full: " + deal.CarName + " group has " + deal.JoinedCount +
                      " of " + deal.TargetGroupSize + " buyers. Join before seats finish.";
                var targets = new HashSet<int>(WishlistUserIdsForDeal(deal.DealId));
                for (int bp = 1; ; bp++)
                {
                    var bookings = ListAllBookings(bp, 50);
                    if (bookings.Count == 0) break;
                    foreach (var b in bookings.Where(b => b.DealId == deal.DealId && b.Status != "Cancelled"))
                        targets.Add(b.BuyerId);
                    if (bookings.Count < 50) break;
                }
                foreach (int userId in targets)
                {
                    if (NotificationSentToday(userId, message)) continue;
                    Notify(userId, message, closingSoon ? "Deadline" : "DealUpdate", deal.DealId);
                    sent++;
                }
            }
        }
        return sent;
    }

    public (long TokensPending, long PendingProofs, long PendingRefunds, long OpenTickets) AdminCounts()
        => (ScalarLong("SELECT COALESCE(SUM(Amount),0) FROM Tokens WHERE Status='TokenPending'"),
            ScalarLong("SELECT COUNT(*) FROM PaymentProofs WHERE Status='Pending'"),
            ScalarLong("SELECT COUNT(*) FROM RefundRequests WHERE Status IN ('Requested','Approved')"),
            ScalarLong("SELECT COUNT(*) FROM SupportTickets WHERE Status IN ('Open','Answered')"));

    public bool HasSubmittedCnic(int userId)
        => ScalarLong("SELECT COUNT(*) FROM Users WHERE UserId=@id AND CnicHash IS NOT NULL AND CnicHash<>''",
            ("@id", userId)) > 0;
    public void RevokeSessions(int userId)
        => Execute("DELETE FROM Sessions WHERE UserId=@id", ("@id", userId));
}
