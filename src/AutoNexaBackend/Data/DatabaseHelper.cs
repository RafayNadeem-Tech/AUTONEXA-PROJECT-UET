using System.Data;
using AutoNexaBackend.Services;
using MySqlConnector;

namespace AutoNexaBackend.Data;

// DatabaseHelper is the ONLY class that talks to the SQL database:
// MySQL 8.0 (InnoDB) through MySqlConnector. This is the C#/.NET +
// MySQL stack the project requires: the database teacher sees the
// same tables/rows in MySQL Workbench (database/autonexa_mysql_
// schema.sql + autonexa_demo_queries.sql) that this C# code writes.
// Connection secret comes ONLY from the AUTONEXA_MYSQL_CONNECTION
// environment variable (Program.cs). No password in code or zip.
// All SQL is parameterized (@name), never string-joined user input,
// which prevents SQL injection. Money = BIGINT whole PKR, percent =
// DOUBLE, boolean = TINYINT 0/1, dates = UTC ISO-8601 text written by
// C# (same value in Workbench and on the phone; see schema comments).
public partial class DatabaseHelper
{
    private readonly string connectionString;
    public string DatabaseName { get; }
    public string ServerName { get; }

    public DatabaseHelper(string mysqlConnectionString)
    {
        if (string.IsNullOrWhiteSpace(mysqlConnectionString))
            throw new InvalidOperationException(
                "AUTONEXA_MYSQL_CONNECTION is not set. Set it in the same " +
                "PowerShell window before running the backend, for example: " +
                "$env:AUTONEXA_MYSQL_CONNECTION = \"Server=127.0.0.1;Port=3306;" +
                "Database=autonexa;User ID=autonexa_app;Password=<typed-on-laptop-only>\"");
        var builder = new MySqlConnectionStringBuilder(mysqlConnectionString)
        {
            // TINYINT 0/1 columns must read back as numbers, not bool.
            TreatTinyAsBoolean = false,
            Pooling = true,
            AllowUserVariables = false,
            ConnectionTimeout = 15,
            DefaultCommandTimeout = 30,
            CharacterSet = "utf8mb4"
        };
        if (string.IsNullOrWhiteSpace(builder.Server) ||
            string.IsNullOrWhiteSpace(builder.Database) ||
            string.IsNullOrWhiteSpace(builder.UserID))
            throw new InvalidOperationException(
                "AUTONEXA_MYSQL_CONNECTION must contain Server, Database and " +
                "User ID (and Password). Example: Server=127.0.0.1;Port=3306;" +
                "Database=autonexa;User ID=autonexa_app;Password=<typed-on-laptop-only>");
        connectionString = builder.ConnectionString;
        DatabaseName = builder.Database;
        ServerName = builder.Server + ":" + builder.Port;
        CreateTables();
        SeedIfEmpty();
    }

    private MySqlConnection Open()
    {
        var c = new MySqlConnection(connectionString);
        c.Open();
        return c;
    }

    // Run many SQL steps as ONE unit: all succeed or all roll back.
    // MySQL/InnoDB row locks do the serialising the old embedded
    // database did with one writer lock: every check-then-write that
    // must not race (last seat, OTP guesses, proof review, refund
    // state, quotas) first SELECTs its guard row FOR UPDATE inside
    // this transaction, and unique guard keys are the backstop.
    internal T InTransaction<T>(Func<MySqlConnection, MySqlTransaction, T> work)
    {
        using var c = Open();
        using var tx = c.BeginTransaction(IsolationLevel.RepeatableRead);
        try { T result = work(c, tx); tx.Commit(); return result; }
        catch { try { tx.Rollback(); } catch { /* connection already gone */ } throw; }
    }
    internal void InTransaction(Action<MySqlConnection, MySqlTransaction> work)
        => InTransaction<object>((c, tx) => { work(c, tx); return null; });

    internal static int Exec(MySqlConnection c, MySqlTransaction tx, string sql,
        params (string, object?)[] p)
    {
        using var cmd = c.CreateCommand(); cmd.Transaction = tx; cmd.CommandText = sql;
        foreach (var (n, v) in p) Add(cmd, n, v);
        return cmd.ExecuteNonQuery();
    }
    internal static long Scalar(MySqlConnection c, MySqlTransaction tx, string sql,
        params (string, object?)[] p)
    {
        using var cmd = c.CreateCommand(); cmd.Transaction = tx; cmd.CommandText = sql;
        foreach (var (n, v) in p) Add(cmd, n, v);
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0);
    }

    // Lock one guard row FOR UPDATE inside a transaction. Callers do
    // this before a count/state check so parallel requests serialise
    // instead of both passing the check (quota, last-seat, money).
    internal static void LockRow(MySqlConnection c, MySqlTransaction tx,
        string sql, params (string, object?)[] p) => Scalar(c, tx, sql, p);

    // Execute an INSERT and return its AUTO_INCREMENT id
    // (MySQL LAST_INSERT_ID, read by the connector on this connection,
    // so parallel inserts can never return each other's id).
    private static int InsertId(MySqlCommand cmd)
    {
        cmd.ExecuteNonQuery();
        return (int)cmd.LastInsertedId;
    }

    // Reader helpers: MySQL returns Int64 for COUNT/SUM and BIGINT
    // money, Double for percent. Convert, never assume one CLR type.
    private static int I(MySqlDataReader r, int i) => Convert.ToInt32(r.GetValue(i));
    private static long L(MySqlDataReader r, int i) => Convert.ToInt64(r.GetValue(i));
    private static double D(MySqlDataReader r, int i) => Convert.ToDouble(r.GetValue(i));
    private static string S(MySqlDataReader r, int i) =>
        r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i)) ?? "";

    // Add a column to an existing database only when it is missing
    // (upgrade path; fresh databases already have every column from
    // CreateTables / the Workbench schema script).
    private void EnsureColumn(MySqlConnection c, string table, string column,
        string definition, HashSet<string> knownColumns = null)
    {
        if (knownColumns != null && knownColumns.Contains(table + "." + column)) return;
        // Internal constant identifiers only; refuse anything else.
        foreach (string ident in new[] { table, column })
            if (ident.Length == 0 || ident.Any(ch => !char.IsLetterOrDigit(ch) && ch != '_'))
                throw new InvalidOperationException("Bad column identifier: " + ident);
        using var check = c.CreateCommand();
        check.CommandText = @"SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @t AND COLUMN_NAME = @col";
        Add(check, "@t", table); Add(check, "@col", column);
        if (Convert.ToInt64(check.ExecuteScalar() ?? 0) > 0) return;
        using var alter = c.CreateCommand();
        alter.CommandText = "ALTER TABLE `" + table + "` ADD COLUMN `" + column + "` " + definition;
        alter.ExecuteNonQuery();
    }

    private static void Add(MySqlCommand cmd, string name, object? value)
        => cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);

    // Create every table IF NOT EXISTS. This DDL is the same schema as
    // database/autonexa_mysql_schema.sql (the Workbench script the
    // database teacher runs); keep the two in step. Running the
    // Workbench script first is the demo path; this code path makes a
    // fresh empty autonexa database work even without it.
    private void CreateTables()
    {
        using var c = Open();
        // One INFORMATION_SCHEMA read, then create only missing tables
        // (fast restart; first start on an empty database creates all).
        var knownTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var knownColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var q = c.CreateCommand())
        {
            q.CommandText = @"SELECT TABLE_NAME,COLUMN_NAME
                FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = DATABASE()";
            using var r = q.ExecuteReader();
            while (r.Read())
            {
                knownTables.Add(S(r, 0));
                knownColumns.Add(S(r, 0) + "." + S(r, 1));
            }
        }
        foreach (string ddl in TableDdl)
        {
            string table = ddl.Split(' ')[5]; // CREATE TABLE IF NOT EXISTS <name>
            if (knownTables.Contains(table)) continue;
            using var cmd = c.CreateCommand();
            cmd.CommandText = ddl;
            cmd.ExecuteNonQuery();
        }
        // Upgrade columns for a database created by an older build.
        EnsureColumn(c, "Vehicles", "City", "VARCHAR(80) NULL", knownColumns);
        EnsureColumn(c, "Vehicles", "PriceSource", "VARCHAR(255) NULL", knownColumns);
        EnsureColumn(c, "Vehicles", "PriceDate", "VARCHAR(40) NULL", knownColumns);
        EnsureColumn(c, "Vehicles", "Features", "TEXT NULL", knownColumns);
        EnsureColumn(c, "Vehicles", "ConditionNotes", "TEXT NULL", knownColumns);
        EnsureColumn(c, "Vehicles", "UpdatedDate", "VARCHAR(40) NULL", knownColumns);
        EnsureColumn(c, "Vehicles", "OwnerUserId", "INT NULL", knownColumns);
        EnsureColumn(c, "Vehicles", "ApprovalStatus", "VARCHAR(20) NOT NULL DEFAULT 'Approved'", knownColumns);
        EnsureColumn(c, "Notifications", "RelatedDealId", "INT NULL", knownColumns);
        EnsureColumn(c, "Notifications", "RelatedBookingId", "INT NULL", knownColumns);
        EnsureColumn(c, "PaymentProofs", "Purpose", "VARCHAR(20) NOT NULL DEFAULT 'Token'", knownColumns);
        EnsureColumn(c, "PaymentProofs", "PaymentId", "INT NULL", knownColumns);
        EnsureColumn(c, "PaymentProofs", "ReviewedBy", "INT NULL", knownColumns);
        EnsureColumn(c, "PaymentProofs", "ReviewedDate", "VARCHAR(40) NULL", knownColumns);
        EnsureColumn(c, "Payments", "VerifiedBy", "INT NULL", knownColumns);
        EnsureColumn(c, "Payments", "VerifiedDate", "VARCHAR(40) NULL", knownColumns);
        EnsureColumn(c, "RefundRequests", "BankName", "VARCHAR(120) NULL", knownColumns);
        EnsureColumn(c, "RefundRequests", "AccountTitle", "VARCHAR(120) NULL", knownColumns);
        EnsureColumn(c, "RefundRequests", "AccountNumber", "VARCHAR(512) NULL", knownColumns);
        EnsureColumn(c, "SupportTickets", "Category", "VARCHAR(40) NOT NULL DEFAULT 'General'", knownColumns);
        EnsureColumn(c, "Inspections", "Checklist", "TEXT NULL", knownColumns);
        EnsureColumn(c, "Bookings", "UpdatedDate", "VARCHAR(40) NULL", knownColumns);
        EnsureColumn(c, "Bookings", "TokenDeadline", "VARCHAR(40) NULL", knownColumns);
        EnsureColumn(c, "Users", "UpdatedDate", "VARCHAR(40) NULL", knownColumns);
        EnsureColumn(c, "GroupDeals", "SnapshotBasePrice", "BIGINT NULL", knownColumns);
        EnsureColumn(c, "GroupDeals", "SnapshotCarName", "VARCHAR(160) NULL", knownColumns);
        EnsureColumn(c, "OtpCodes", "AttemptId", "VARCHAR(128) NULL", knownColumns);
        EnsureColumn(c, "Sessions", "CreatedDate", "VARCHAR(40) NULL", knownColumns);
        EnsureColumn(c, "PaymentProofs", "FileHash", "VARCHAR(128) NULL", knownColumns);
        EnsureColumn(c, "PaymentProofs", "ExpectedAmount", "BIGINT NULL", knownColumns);
        EnsureColumn(c, "DealerDocuments", "FileHash", "VARCHAR(128) NULL", knownColumns);
        EnsureColumn(c, "CarImages", "FileHash", "VARCHAR(128) NULL", knownColumns);
        EnsureColumn(c, "AuditLog", "IpHash", "VARCHAR(128) NULL", knownColumns);
        EnsureColumn(c, "AuditLog", "UserAgent", "VARCHAR(512) NULL", knownColumns);
        // Backfills (no-op on a fresh database). MySQL cannot UPDATE a
        // table from a subquery on itself, so the pay-order cleanup
        // joins a derived table instead.
        using (var fix = c.CreateCommand())
        {
            fix.CommandText = @"
UPDATE GroupDeals d JOIN Vehicles v ON v.VehicleId = d.VehicleId
  SET d.SnapshotBasePrice = v.BasePrice,
      d.SnapshotCarName = CONCAT(v.Make, ' ', v.Model)
  WHERE d.SnapshotBasePrice IS NULL";
            fix.ExecuteNonQuery();
            fix.CommandText = @"
UPDATE Sessions
  SET CreatedDate = DATE_FORMAT(
        DATE_SUB(STR_TO_DATE(LEFT(ExpiryTime, 19), '%Y-%m-%dT%H:%i:%s'), INTERVAL 7 DAY),
        '%Y-%m-%dT%H:%i:%s.0000000Z')
  WHERE CreatedDate IS NULL";
            fix.ExecuteNonQuery();
            fix.CommandText = @"
UPDATE Bookings
  SET TokenDeadline = DATE_FORMAT(
        DATE_ADD(STR_TO_DATE(LEFT(BookingDate, 19), '%Y-%m-%dT%H:%i:%s'), INTERVAL 48 HOUR),
        '%Y-%m-%dT%H:%i:%s.0000000Z')
  WHERE TokenDeadline IS NULL AND Status = 'TokenPending'";
            fix.ExecuteNonQuery();
            // One pending pay-order per booking: reject older duplicates.
            fix.CommandText = @"
UPDATE Payments p
  JOIN (SELECT BookingId, MAX(PaymentId) AS KeepId FROM Payments
        WHERE PaymentType = 'PayOrder' AND Status = 'PendingVerification'
        GROUP BY BookingId) k ON k.BookingId = p.BookingId
  SET p.Status = 'Rejected'
  WHERE p.PaymentType = 'PayOrder' AND p.Status = 'PendingVerification'
    AND p.PaymentId <> k.KeepId";
            fix.ExecuteNonQuery();
        }
        // Encrypt any plaintext refund bank account numbers at rest.
        try {
            var plain = new List<(int, string)>();
            using (var q = c.CreateCommand())
            {
                q.CommandText = "SELECT RefundId,AccountNumber FROM RefundRequests WHERE AccountNumber IS NOT NULL AND AccountNumber<>'' AND AccountNumber NOT LIKE 'enc:v1:%'";
                using var r = q.ExecuteReader();
                while (r.Read()) plain.Add((I(r, 0), S(r, 1)));
            }
            foreach (var (refundId, account) in plain)
            {
                using var u = c.CreateCommand();
                u.CommandText = "UPDATE RefundRequests SET AccountNumber=@a WHERE RefundId=@id";
                Add(u, "@a", HashPepper.EncryptField(account)); Add(u, "@id", refundId);
                u.ExecuteNonQuery();
            }
        } catch { /* pepper not ready in some test path; reads still work */ }
    }

    // 16 proposal tables first, then 16 extra app tables.
    private static readonly string[] TableDdl =
    {
        @"CREATE TABLE IF NOT EXISTS Users (
  UserId INT NOT NULL AUTO_INCREMENT,
  FullName VARCHAR(255) NOT NULL,
  Cnic VARCHAR(32) NULL COMMENT 'Legacy column, kept NULL; CNIC is stored hashed only',
  PhoneNumber VARCHAR(32) NOT NULL,
  Email VARCHAR(320) NOT NULL,
  PasswordHash VARCHAR(255) NOT NULL COMMENT 'Salted hash, never plain password',
  Salt VARCHAR(255) NOT NULL,
  DateRegistered VARCHAR(40) NOT NULL COMMENT 'UTC ISO-8601 text',
  Role VARCHAR(20) NOT NULL DEFAULT 'Buyer' COMMENT 'Buyer | Dealer | Admin',
  IsEmailVerified TINYINT NOT NULL DEFAULT 0,
  IsActive TINYINT NOT NULL DEFAULT 1,
  FailedLoginCount INT NOT NULL DEFAULT 0,
  LockoutUntil VARCHAR(40) NULL,
  CnicHash VARCHAR(128) NULL COMMENT 'HMAC hash, never plain CNIC',
  CnicMasked VARCHAR(32) NULL,
  IdentityStatus VARCHAR(32) NOT NULL DEFAULT 'NotSubmitted',
  ReferralCode VARCHAR(16) NULL,
  ReferredByUserId INT NULL,
  UpdatedDate VARCHAR(40) NULL,
  AdminGuard TINYINT GENERATED ALWAYS AS
    (CASE WHEN Role = 'Admin' THEN 1 ELSE NULL END) STORED
    COMMENT '1 only for Admin: unique key below = one Admin only',
  CnicHashGuard VARCHAR(128) GENERATED ALWAYS AS (NULLIF(CnicHash, '')) STORED,
  ReferralGuard VARCHAR(16) GENERATED ALWAYS AS (NULLIF(ReferralCode, '')) STORED,
  PRIMARY KEY (UserId),
  UNIQUE KEY UX_Users_Email (Email),
  UNIQUE KEY UX_Users_OneAdmin (AdminGuard),
  UNIQUE KEY UX_Users_CnicHash (CnicHashGuard),
  UNIQUE KEY UX_Users_Referral (ReferralGuard),
  KEY IX_Users_Name (FullName),
  CONSTRAINT FK_Users_ReferredBy FOREIGN KEY (ReferredByUserId)
    REFERENCES Users (UserId) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 1/16: login accounts'",
        @"CREATE TABLE IF NOT EXISTS Buyers (
  BuyerId INT NOT NULL,
  IsVerified TINYINT NOT NULL DEFAULT 0,
  VerifiedOn VARCHAR(40) NULL,
  Budget BIGINT NOT NULL DEFAULT 0,
  PreferredModel VARCHAR(120) NULL,
  IsFinanced TINYINT NOT NULL DEFAULT 0,
  BankPreApprovalRef VARCHAR(120) NULL,
  PRIMARY KEY (BuyerId),
  CONSTRAINT FK_Buyers_User FOREIGN KEY (BuyerId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 2/16: buyer profiles'",
        @"CREATE TABLE IF NOT EXISTS Dealers (
  DealerId INT NOT NULL,
  DealershipName VARCHAR(255) NULL,
  ShowroomAddress VARCHAR(255) NULL,
  City VARCHAR(80) NULL,
  Ntn VARCHAR(32) NULL,
  IsVerified TINYINT NOT NULL DEFAULT 0,
  VerifiedOn VARCHAR(40) NULL,
  Rating DOUBLE NOT NULL DEFAULT 0,
  TotalDealsCompleted INT NOT NULL DEFAULT 0,
  PRIMARY KEY (DealerId),
  CONSTRAINT FK_Dealers_User FOREIGN KEY (DealerId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 3/16: dealer profiles'",
        @"CREATE TABLE IF NOT EXISTS Admins (
  AdminId INT NOT NULL,
  AdminLevel VARCHAR(40) NULL,
  LastLogin VARCHAR(40) NULL,
  PRIMARY KEY (AdminId),
  CONSTRAINT FK_Admins_User FOREIGN KEY (AdminId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 4/16: the single Admin profile'",
        @"CREATE TABLE IF NOT EXISTS Vehicles (
  VehicleId INT NOT NULL AUTO_INCREMENT,
  Make VARCHAR(60) NOT NULL,
  Model VARCHAR(80) NOT NULL,
  `Year` INT NOT NULL,
  BasePrice BIGINT NOT NULL COMMENT 'Whole PKR',
  Colour VARCHAR(60) NULL,
  IsAvailable TINYINT NOT NULL DEFAULT 1,
  VehicleType VARCHAR(20) NOT NULL COMMENT 'New | Used',
  FuelType VARCHAR(30) NOT NULL DEFAULT 'Petrol',
  Seats INT NOT NULL DEFAULT 5,
  City VARCHAR(80) NULL,
  PriceSource VARCHAR(255) NULL,
  PriceDate VARCHAR(40) NULL,
  Features TEXT NULL,
  ConditionNotes TEXT NULL,
  UpdatedDate VARCHAR(40) NULL,
  OwnerUserId INT NULL COMMENT 'Dealer who submitted the car; NULL = Admin car',
  ApprovalStatus VARCHAR(20) NOT NULL DEFAULT 'Approved'
    COMMENT 'Approved | Pending | Rejected (dealer cars start Pending)',
  PRIMARY KEY (VehicleId),
  KEY IX_Vehicles_MakeType (Make, VehicleType, IsAvailable),
  KEY IX_Vehicles_Owner (OwnerUserId, ApprovalStatus),
  CONSTRAINT FK_Vehicles_Owner FOREIGN KEY (OwnerUserId)
    REFERENCES Users (UserId) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 5/16: car catalogue (Cars screen)'",
        @"CREATE TABLE IF NOT EXISTS NewCars (
  VehicleId INT NOT NULL,
  Variant VARCHAR(80) NULL,
  Transmission VARCHAR(40) NULL,
  EngineCapacityCc INT NULL,
  GroupDiscountPercent DOUBLE NOT NULL DEFAULT 0,
  EstimatedDeliveryDays INT NOT NULL DEFAULT 60,
  PRIMARY KEY (VehicleId),
  CONSTRAINT FK_NewCars_Vehicle FOREIGN KEY (VehicleId)
    REFERENCES Vehicles (VehicleId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 6/16: new-car details'",
        @"CREATE TABLE IF NOT EXISTS UsedCars (
  VehicleId INT NOT NULL,
  MileageKm INT NULL,
  `Condition` VARCHAR(80) NULL,
  InspectionStatus VARCHAR(40) NULL,
  RegistrationNumber VARCHAR(32) NULL,
  ChassisNumber VARCHAR(64) NULL,
  NumberOfOwners INT NULL,
  PRIMARY KEY (VehicleId),
  CONSTRAINT FK_UsedCars_Vehicle FOREIGN KEY (VehicleId)
    REFERENCES Vehicles (VehicleId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 7/16: used-car details'",
        @"CREATE TABLE IF NOT EXISTS GroupDeals (
  DealId INT NOT NULL AUTO_INCREMENT,
  VehicleId INT NOT NULL,
  DealerId INT NULL COMMENT 'Winning/assigned dealer user id',
  TargetGroupSize INT NOT NULL,
  Status VARCHAR(30) NOT NULL COMMENT 'Open | PriceLocked | Closed | Cancelled',
  CreatedDate VARCHAR(40) NOT NULL,
  DeadlineDate VARCHAR(40) NOT NULL COMMENT 'yyyy-MM-dd',
  NegotiatedPrice BIGINT NULL COMMENT 'Locked price per car, whole PKR',
  DiscountPercent DOUBLE NOT NULL DEFAULT 0,
  CommissionPercent DOUBLE NOT NULL DEFAULT 1,
  SnapshotBasePrice BIGINT NULL,
  SnapshotCarName VARCHAR(160) NULL,
  PRIMARY KEY (DealId),
  KEY IX_Deals_StatusDeadline (Status, DeadlineDate),
  KEY IX_Deals_Vehicle (VehicleId, Status),
  CONSTRAINT FK_GroupDeals_Vehicle FOREIGN KEY (VehicleId)
    REFERENCES Vehicles (VehicleId),
  CONSTRAINT FK_GroupDeals_Dealer FOREIGN KEY (DealerId)
    REFERENCES Users (UserId) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 8/16: group deals (Deals screen)'",
        @"CREATE TABLE IF NOT EXISTS Bookings (
  BookingId INT NOT NULL AUTO_INCREMENT,
  BuyerId INT NOT NULL,
  DealId INT NOT NULL,
  BookingDate VARCHAR(40) NOT NULL,
  Status VARCHAR(30) NOT NULL
    COMMENT 'TokenPending | TokenPaid | PayOrderPending | Confirmed | Cancelled',
  DeliveryStage VARCHAR(30) NOT NULL DEFAULT 'Booked',
  UpdatedDate VARCHAR(40) NULL,
  TokenDeadline VARCHAR(40) NULL COMMENT 'Unpaid seat expires after 48 hours',
  ActiveGuard TINYINT GENERATED ALWAYS AS
    (CASE WHEN Status <> 'Cancelled' THEN 1 ELSE NULL END) STORED,
  PRIMARY KEY (BookingId),
  UNIQUE KEY UX_Bookings_Active (BuyerId, DealId, ActiveGuard)
    COMMENT 'One active seat per buyer per deal; cancelled history is free',
  KEY IX_Bookings_Deal (DealId, Status),
  KEY IX_Bookings_Buyer (BuyerId, BookingId DESC),
  CONSTRAINT FK_Bookings_Buyer FOREIGN KEY (BuyerId) REFERENCES Users (UserId),
  CONSTRAINT FK_Bookings_Deal FOREIGN KEY (DealId) REFERENCES GroupDeals (DealId)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 9/16: buyer seats in deals'",
        @"CREATE TABLE IF NOT EXISTS Tokens (
  TokenId INT NOT NULL AUTO_INCREMENT,
  BookingId INT NOT NULL,
  Amount BIGINT NOT NULL,
  PaymentDate VARCHAR(40) NULL,
  Status VARCHAR(30) NOT NULL
    COMMENT 'TokenPending | Held | RefundRequested | RefundApproved | Refunded | Cancelled',
  RefundDate VARCHAR(40) NULL,
  PRIMARY KEY (TokenId),
  UNIQUE KEY UX_Tokens_Booking (BookingId),
  CONSTRAINT FK_Tokens_Booking FOREIGN KEY (BookingId)
    REFERENCES Bookings (BookingId)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 10/16: refundable tokens'",
        @"CREATE TABLE IF NOT EXISTS Payments (
  PaymentId INT NOT NULL AUTO_INCREMENT,
  BookingId INT NOT NULL,
  Amount BIGINT NOT NULL,
  PaymentDate VARCHAR(40) NULL,
  Status VARCHAR(30) NOT NULL
    COMMENT 'PendingVerification | Completed | Rejected | Refunded',
  PaymentType VARCHAR(20) NOT NULL COMMENT 'Token | PayOrder',
  ReceivedBy VARCHAR(120) NULL,
  ReceiptNumber VARCHAR(64) NULL,
  PayOrderNumber VARCHAR(64) NULL,
  BankName VARCHAR(120) NULL,
  Branch VARCHAR(120) NULL,
  PayOrderDate VARCHAR(40) NULL,
  PayableTo VARCHAR(120) NULL,
  VerifiedBy INT NULL,
  VerifiedDate VARCHAR(40) NULL,
  ReceiptGuard VARCHAR(64) GENERATED ALWAYS AS (NULLIF(ReceiptNumber, '')) STORED,
  PendingPayOrderGuard TINYINT GENERATED ALWAYS AS
    (CASE WHEN PaymentType = 'PayOrder' AND Status = 'PendingVerification'
          THEN 1 ELSE NULL END) STORED,
  PRIMARY KEY (PaymentId),
  UNIQUE KEY UX_Payments_Receipt (ReceiptGuard),
  UNIQUE KEY UX_Payments_OnePendingPayOrder (BookingId, PendingPayOrderGuard),
  KEY IX_Payments_BookingStatus (BookingId, Status, PaymentType),
  CONSTRAINT FK_Payments_Booking FOREIGN KEY (BookingId)
    REFERENCES Bookings (BookingId),
  CONSTRAINT FK_Payments_VerifiedBy FOREIGN KEY (VerifiedBy)
    REFERENCES Users (UserId) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 11/16: payments'",
        @"CREATE TABLE IF NOT EXISTS Quotes (
  QuoteId INT NOT NULL AUTO_INCREMENT,
  DealerId INT NOT NULL,
  DealId INT NOT NULL,
  QuotedPrice BIGINT NOT NULL,
  DiscountPercent DOUBLE NOT NULL DEFAULT 0,
  ValidUntil VARCHAR(40) NOT NULL COMMENT 'yyyy-MM-dd',
  DeliveryDays INT NOT NULL DEFAULT 60,
  Notes TEXT NULL,
  Status VARCHAR(20) NOT NULL DEFAULT 'Pending'
    COMMENT 'Pending | Accepted | Rejected | Withdrawn',
  PendingGuard TINYINT GENERATED ALWAYS AS
    (CASE WHEN Status = 'Pending' THEN 1 ELSE NULL END) STORED,
  PRIMARY KEY (QuoteId),
  UNIQUE KEY UX_Quotes_Pending (DealerId, DealId, PendingGuard)
    COMMENT 'One pending quote per dealer per deal',
  KEY IX_Quotes_Deal (DealId, Status, QuotedPrice),
  CONSTRAINT FK_Quotes_Dealer FOREIGN KEY (DealerId) REFERENCES Users (UserId),
  CONSTRAINT FK_Quotes_Deal FOREIGN KEY (DealId) REFERENCES GroupDeals (DealId)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 12/16: dealer quotes'",
        @"CREATE TABLE IF NOT EXISTS Negotiations (
  NegotiationId INT NOT NULL AUTO_INCREMENT,
  DealId INT NOT NULL,
  RoundNumber INT NOT NULL DEFAULT 1,
  Status VARCHAR(30) NOT NULL DEFAULT 'In Progress',
  LastUpdated VARCHAR(40) NULL,
  PRIMARY KEY (NegotiationId),
  UNIQUE KEY UX_Negotiations_Deal (DealId),
  CONSTRAINT FK_Negotiations_Deal FOREIGN KEY (DealId)
    REFERENCES GroupDeals (DealId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 13/16: negotiations'",
        @"CREATE TABLE IF NOT EXISTS Notifications (
  NotificationId INT NOT NULL AUTO_INCREMENT,
  UserId INT NOT NULL,
  Message TEXT NOT NULL,
  Type VARCHAR(40) NOT NULL,
  SentDate VARCHAR(40) NOT NULL,
  IsRead TINYINT NOT NULL DEFAULT 0,
  RelatedDealId INT NULL,
  RelatedBookingId INT NULL,
  PRIMARY KEY (NotificationId),
  KEY IX_Notifications_User (UserId, IsRead, NotificationId DESC),
  CONSTRAINT FK_Notifications_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE,
  CONSTRAINT FK_Notifications_Deal FOREIGN KEY (RelatedDealId)
    REFERENCES GroupDeals (DealId) ON DELETE SET NULL,
  CONSTRAINT FK_Notifications_Booking FOREIGN KEY (RelatedBookingId)
    REFERENCES Bookings (BookingId) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 14/16: notifications'",
        @"CREATE TABLE IF NOT EXISTS Inspections (
  InspectionId INT NOT NULL AUTO_INCREMENT,
  UsedCarId INT NOT NULL COMMENT 'Vehicles.VehicleId of the used car',
  InspectorName VARCHAR(120) NULL,
  InspectionDate VARCHAR(40) NULL,
  CheckpointsPassed INT NULL,
  TotalCheckpoints INT NULL,
  Result VARCHAR(40) NULL,
  ReportNotes TEXT NULL,
  Checklist TEXT NULL,
  PRIMARY KEY (InspectionId),
  KEY IX_Inspections_Car (UsedCarId, InspectionId DESC),
  CONSTRAINT FK_Inspections_Vehicle FOREIGN KEY (UsedCarId)
    REFERENCES Vehicles (VehicleId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 15/16: inspections'",
        @"CREATE TABLE IF NOT EXISTS Receipts (
  ReceiptId INT NOT NULL AUTO_INCREMENT,
  PaymentId INT NOT NULL,
  ReceiptNumber VARCHAR(64) NOT NULL,
  IssuedDate VARCHAR(40) NOT NULL,
  Amount BIGINT NOT NULL,
  IssuedTo VARCHAR(255) NULL,
  PRIMARY KEY (ReceiptId),
  UNIQUE KEY UX_Receipts_Number (ReceiptNumber),
  KEY IX_Receipts_Payment (PaymentId),
  CONSTRAINT FK_Receipts_Payment FOREIGN KEY (PaymentId)
    REFERENCES Payments (PaymentId)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 16/16: receipts'",
        @"CREATE TABLE IF NOT EXISTS OtpCodes (
  OtpId INT NOT NULL AUTO_INCREMENT,
  UserId INT NOT NULL,
  OtpHash VARCHAR(128) NOT NULL,
  Purpose VARCHAR(32) NOT NULL COMMENT 'SignUp | Login | ForgotPassword | ...',
  ExpiryTime VARCHAR(40) NOT NULL,
  Attempts INT NOT NULL DEFAULT 0 COMMENT 'Maximum 3 guesses per code',
  IsUsed TINYINT NOT NULL DEFAULT 0,
  CreatedTime VARCHAR(40) NOT NULL,
  AttemptId VARCHAR(128) NULL COMMENT 'Hash of the password-verified attempt id',
  PRIMARY KEY (OtpId),
  KEY IX_Otp_UserPurpose (UserId, Purpose, CreatedTime DESC),
  CONSTRAINT FK_OtpCodes_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: email OTP hashes'",
        @"CREATE TABLE IF NOT EXISTS Sessions (
  SessionId INT NOT NULL AUTO_INCREMENT,
  UserId INT NOT NULL,
  TokenHash VARCHAR(128) NOT NULL,
  ExpiryTime VARCHAR(40) NOT NULL,
  CreatedDate VARCHAR(40) NULL COMMENT 'Absolute cap: 7 days from creation',
  PRIMARY KEY (SessionId),
  UNIQUE KEY UX_Sessions_TokenHash (TokenHash),
  KEY IX_Sessions_User (UserId, ExpiryTime),
  CONSTRAINT FK_Sessions_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: login sessions'",
        @"CREATE TABLE IF NOT EXISTS DealerApplications (
  ApplicationId INT NOT NULL AUTO_INCREMENT,
  UserId INT NOT NULL,
  ShopName VARCHAR(255) NOT NULL,
  Address VARCHAR(255) NULL,
  City VARCHAR(80) NULL,
  Phone VARCHAR(32) NULL,
  DocumentNote TEXT NULL,
  Status VARCHAR(20) NOT NULL DEFAULT 'Pending',
  CreatedDate VARCHAR(40) NOT NULL,
  ReviewNote TEXT NULL,
  PRIMARY KEY (ApplicationId),
  KEY IX_DealerApps_User (UserId, ApplicationId DESC),
  CONSTRAINT FK_DealerApps_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: dealer applications'",
        @"CREATE TABLE IF NOT EXISTS RefundRequests (
  RefundId INT NOT NULL AUTO_INCREMENT,
  BookingId INT NOT NULL,
  UserId INT NOT NULL,
  Reason TEXT NULL,
  Status VARCHAR(20) NOT NULL DEFAULT 'Requested',
  RequestedDate VARCHAR(40) NOT NULL,
  ProcessedDate VARCHAR(40) NULL,
  AdminNote TEXT NULL,
  BankName VARCHAR(120) NULL,
  AccountTitle VARCHAR(120) NULL,
  AccountNumber VARCHAR(512) NULL COMMENT 'Encrypted at rest',
  OpenGuard TINYINT GENERATED ALWAYS AS
    (CASE WHEN Status IN ('Requested', 'Approved') THEN 1 ELSE NULL END) STORED,
  PRIMARY KEY (RefundId),
  UNIQUE KEY UX_Refunds_Open (BookingId, OpenGuard)
    COMMENT 'One open refund per booking',
  KEY IX_Refunds_Status (Status, RefundId DESC),
  KEY IX_Refunds_User (UserId, RefundId DESC),
  CONSTRAINT FK_Refunds_Booking FOREIGN KEY (BookingId)
    REFERENCES Bookings (BookingId),
  CONSTRAINT FK_Refunds_User FOREIGN KEY (UserId) REFERENCES Users (UserId)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: refund requests'",
        @"CREATE TABLE IF NOT EXISTS PaymentProofs (
  ProofId INT NOT NULL AUTO_INCREMENT,
  BookingId INT NOT NULL,
  UserId INT NOT NULL,
  FileName VARCHAR(255) NOT NULL,
  ContentType VARCHAR(100) NOT NULL,
  SizeBytes INT NOT NULL,
  StoredPath VARCHAR(512) NOT NULL COMMENT 'Random name under uploads folder',
  Status VARCHAR(20) NOT NULL DEFAULT 'Pending',
  UploadedDate VARCHAR(40) NOT NULL,
  AdminNote TEXT NULL,
  Purpose VARCHAR(20) NOT NULL DEFAULT 'Token' COMMENT 'Token | PayOrder',
  PaymentId INT NULL COMMENT 'Proof is bound to exactly one payment',
  ReviewedBy INT NULL,
  ReviewedDate VARCHAR(40) NULL,
  FileHash VARCHAR(128) NULL COMMENT 'SHA-256: duplicate proof detection',
  ExpectedAmount BIGINT NULL COMMENT 'Server-computed amount that must match',
  PRIMARY KEY (ProofId),
  KEY IX_Proofs_Status (Status, ProofId DESC),
  KEY IX_Proofs_User (UserId, ProofId DESC),
  KEY IX_Proofs_Hash (FileHash, Status),
  KEY IX_Proofs_Booking (BookingId, Status),
  CONSTRAINT FK_Proofs_Booking FOREIGN KEY (BookingId)
    REFERENCES Bookings (BookingId),
  CONSTRAINT FK_Proofs_User FOREIGN KEY (UserId) REFERENCES Users (UserId),
  CONSTRAINT FK_Proofs_Payment FOREIGN KEY (PaymentId)
    REFERENCES Payments (PaymentId) ON DELETE SET NULL,
  CONSTRAINT FK_Proofs_ReviewedBy FOREIGN KEY (ReviewedBy)
    REFERENCES Users (UserId) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: payment proof uploads'",
        @"CREATE TABLE IF NOT EXISTS SupportTickets (
  TicketId INT NOT NULL AUTO_INCREMENT,
  UserId INT NOT NULL,
  Subject VARCHAR(255) NOT NULL,
  Message TEXT NOT NULL,
  Status VARCHAR(20) NOT NULL DEFAULT 'Open',
  CreatedDate VARCHAR(40) NOT NULL,
  Category VARCHAR(40) NOT NULL DEFAULT 'General',
  PRIMARY KEY (TicketId),
  KEY IX_Tickets_User (UserId, TicketId DESC),
  CONSTRAINT FK_Tickets_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: support tickets'",
        @"CREATE TABLE IF NOT EXISTS TicketReplies (
  ReplyId INT NOT NULL AUTO_INCREMENT,
  TicketId INT NOT NULL,
  UserId INT NOT NULL,
  Message TEXT NOT NULL,
  CreatedDate VARCHAR(40) NOT NULL,
  PRIMARY KEY (ReplyId),
  KEY IX_TicketReplies_Ticket (TicketId, ReplyId),
  CONSTRAINT FK_TicketReplies_Ticket FOREIGN KEY (TicketId)
    REFERENCES SupportTickets (TicketId) ON DELETE CASCADE,
  CONSTRAINT FK_TicketReplies_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: support ticket replies'",
        @"CREATE TABLE IF NOT EXISTS AuditLog (
  AuditId INT NOT NULL AUTO_INCREMENT,
  ActorUserId INT NULL COMMENT 'NULL = system job',
  Action VARCHAR(80) NOT NULL,
  Details TEXT NULL,
  CreatedDate VARCHAR(40) NOT NULL,
  IpHash VARCHAR(128) NULL,
  UserAgent VARCHAR(512) NULL,
  PRIMARY KEY (AuditId),
  KEY IX_Audit_Created (AuditId DESC),
  CONSTRAINT FK_Audit_Actor FOREIGN KEY (ActorUserId)
    REFERENCES Users (UserId) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: audit log'",
        @"CREATE TABLE IF NOT EXISTS Wishlist (
  UserId INT NOT NULL,
  DealId INT NOT NULL,
  CreatedDate VARCHAR(40) NOT NULL,
  PRIMARY KEY (UserId, DealId),
  CONSTRAINT FK_Wishlist_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE,
  CONSTRAINT FK_Wishlist_Deal FOREIGN KEY (DealId)
    REFERENCES GroupDeals (DealId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: wishlist deals'",
        @"CREATE TABLE IF NOT EXISTS CarImages (
  ImageId INT NOT NULL AUTO_INCREMENT,
  VehicleId INT NOT NULL,
  FileName VARCHAR(255) NOT NULL,
  ContentType VARCHAR(100) NOT NULL,
  SizeBytes INT NOT NULL,
  StoredPath VARCHAR(512) NOT NULL,
  SortOrder INT NOT NULL DEFAULT 0,
  IsMain TINYINT NOT NULL DEFAULT 0,
  UploadedDate VARCHAR(40) NOT NULL,
  FileHash VARCHAR(128) NULL,
  PRIMARY KEY (ImageId),
  KEY IX_CarImages_Vehicle (VehicleId, IsMain DESC, SortOrder),
  CONSTRAINT FK_CarImages_Vehicle FOREIGN KEY (VehicleId)
    REFERENCES Vehicles (VehicleId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: car pictures'",
        @"CREATE TABLE IF NOT EXISTS DealerDocuments (
  DocumentId INT NOT NULL AUTO_INCREMENT,
  ApplicationId INT NULL,
  UserId INT NOT NULL,
  FileName VARCHAR(255) NOT NULL,
  ContentType VARCHAR(100) NOT NULL,
  SizeBytes INT NOT NULL,
  StoredPath VARCHAR(512) NOT NULL,
  Status VARCHAR(20) NOT NULL DEFAULT 'Pending',
  UploadedDate VARCHAR(40) NOT NULL,
  FileHash VARCHAR(128) NULL,
  PRIMARY KEY (DocumentId),
  KEY IX_DealerDocs_User (UserId, DocumentId DESC),
  CONSTRAINT FK_DealerDocs_Application FOREIGN KEY (ApplicationId)
    REFERENCES DealerApplications (ApplicationId) ON DELETE SET NULL,
  CONSTRAINT FK_DealerDocs_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: dealer documents'",
        @"CREATE TABLE IF NOT EXISTS SavedSearches (
  SearchId INT NOT NULL AUTO_INCREMENT,
  UserId INT NOT NULL,
  Name VARCHAR(120) NOT NULL,
  QueryText VARCHAR(500) NULL,
  FiltersJson TEXT NULL,
  CreatedDate VARCHAR(40) NOT NULL,
  PRIMARY KEY (SearchId),
  KEY IX_SavedSearches_User (UserId, SearchId DESC),
  CONSTRAINT FK_SavedSearches_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: saved searches'",
        @"CREATE TABLE IF NOT EXISTS FavouriteCars (
  UserId INT NOT NULL,
  VehicleId INT NOT NULL,
  CreatedDate VARCHAR(40) NOT NULL,
  PRIMARY KEY (UserId, VehicleId),
  CONSTRAINT FK_FavouriteCars_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE,
  CONSTRAINT FK_FavouriteCars_Vehicle FOREIGN KEY (VehicleId)
    REFERENCES Vehicles (VehicleId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: favourite cars'",
        @"CREATE TABLE IF NOT EXISTS AuthAttempts (
  AttemptHash VARCHAR(128) NOT NULL COMMENT 'HMAC hash; phone holds the plain id',
  UserId INT NOT NULL,
  Purpose VARCHAR(32) NOT NULL,
  ExpiryTime VARCHAR(40) NOT NULL,
  CreatedTime VARCHAR(40) NOT NULL,
  LastSentTime VARCHAR(40) NOT NULL,
  ResendCount INT NOT NULL DEFAULT 0,
  IsUsed TINYINT NOT NULL DEFAULT 0,
  PRIMARY KEY (AttemptHash),
  KEY IX_Attempts_User (UserId, Purpose, ExpiryTime),
  CONSTRAINT FK_AuthAttempts_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: OTP auth attempts'",
        @"CREATE TABLE IF NOT EXISTS LoginFailures (
  UserId INT NOT NULL,
  IpHash VARCHAR(128) NOT NULL COMMENT 'Hashed IP, never plain IP',
  FailCount INT NOT NULL DEFAULT 0,
  LockedUntil VARCHAR(40) NULL,
  LastFailure VARCHAR(40) NULL,
  PRIMARY KEY (UserId, IpHash),
  CONSTRAINT FK_LoginFailures_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: login lockout'",
        @"CREATE TABLE IF NOT EXISTS CancellationRequests (
  RequestId INT NOT NULL AUTO_INCREMENT,
  BookingId INT NOT NULL,
  UserId INT NOT NULL,
  Reason TEXT NULL,
  BankName VARCHAR(120) NULL,
  AccountTitle VARCHAR(120) NULL,
  AccountNumber VARCHAR(512) NULL COMMENT 'Encrypted at rest',
  Status VARCHAR(20) NOT NULL DEFAULT 'Pending',
  CreatedDate VARCHAR(40) NOT NULL,
  ReviewedBy INT NULL,
  ReviewNote TEXT NULL,
  PendingGuard TINYINT GENERATED ALWAYS AS
    (CASE WHEN Status = 'Pending' THEN 1 ELSE NULL END) STORED,
  PRIMARY KEY (RequestId),
  UNIQUE KEY UX_CancelReq_Pending (BookingId, PendingGuard)
    COMMENT 'One pending cancellation request per booking',
  KEY IX_CancelReq_Booking (BookingId, Status),
  CONSTRAINT FK_CancelReq_Booking FOREIGN KEY (BookingId)
    REFERENCES Bookings (BookingId),
  CONSTRAINT FK_CancelReq_User FOREIGN KEY (UserId) REFERENCES Users (UserId),
  CONSTRAINT FK_CancelReq_ReviewedBy FOREIGN KEY (ReviewedBy)
    REFERENCES Users (UserId) ON DELETE SET NULL
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: cancellation requests'",
    };

    private long ScalarLong(string sql, params (string, object?)[] p)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in p) Add(cmd, n, v);
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0);
    }

    private int Execute(string sql, params (string, object?)[] p)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in p) Add(cmd, n, v);
        return cmd.ExecuteNonQuery();
    }

    // ---------------- Seed: starter car catalogue ONLY ----------------
    // No users, no deals, no bookings are seeded. The single Admin is
    // created ONLY from the backend terminal (see README) and the
    // Admin creates real deals. Catalogue prices are STARTING values with
    // no verified source/date until Admin edits them (shown honestly):
    // Admin must verify/update them before real launch.
    private void SeedIfEmpty()
    {
        if (ScalarLong("SELECT COUNT(*) FROM Vehicles") > 0) return;
        // make, model, year, used asking price, colour, variant, transmission, cc, bargain%, days, mileage, condition, inspection, fuel, seats
        InsertCar("Suzuki", "Alto", 2021, 2400000, "", "Used", "VXR AGS", "Automatic", 660, 3, 14, 58000, "Good (TEST sample)", "Inspection needed", "Petrol", 5);
        InsertCar("Suzuki", "Cultus", 2021, 2950000, "", "Used", "VXL AGS", "Automatic", 998, 2.5m, 14, 62000, "Good (TEST sample)", "Inspection needed", "Petrol", 5);
        InsertCar("Suzuki", "Wagon R", 2020, 2400000, "", "Used", "VXL AGS", "Automatic", 998, 2.5m, 14, 71000, "Good (TEST sample)", "Inspection needed", "Petrol", 5);
        InsertCar("Honda", "City", 2021, 3950000, "", "Used", "1.2 CVT", "Automatic", 1199, 2, 14, 54000, "Good (TEST sample)", "Inspection needed", "Petrol", 5);
        InsertCar("Toyota", "Yaris", 2021, 3950000, "", "Used", "ATIV CVT", "Automatic", 1329, 2, 14, 49000, "Good (TEST sample)", "Inspection needed", "Petrol", 5);
        InsertCar("Toyota", "Corolla", 2020, 4800000, "", "Used", "Altis 1.6 CVT", "Automatic", 1598, 2.5m, 14, 68000, "Good (TEST sample)", "Inspection needed", "Petrol", 5);
        InsertCar("Honda", "Civic", 2020, 5350000, "", "Used", "Oriel 1.8 CVT", "Automatic", 1799, 2, 14, 61000, "Good (TEST sample)", "Inspection needed", "Petrol", 5);
        InsertCar("Kia", "Sportage", 2020, 5350000, "", "Used", "FWD", "Automatic", 1999, 2, 14, 72000, "Good (TEST sample)", "Inspection needed", "Petrol", 5);
        InsertCar("Hyundai", "Tucson", 2021, 5550000, "", "Used", "GLS", "Automatic", 1999, 2, 14, 55000, "Good (TEST sample)", "Inspection needed", "Petrol", 5);
        // Seed prices are TEST sample used-car asking prices, never claimed live market prices.
        Execute("UPDATE Vehicles SET PriceSource='TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price' WHERE PriceSource=''");
    }

    // ---------------- Users and OTP (Module 1) ----------------
    public int InsertUser(string fullName, string email, string phone, string password, string role, bool verified)
    {
        var (hash, salt) = PasswordHasher.HashPassword(password);
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"INSERT INTO Users(FullName,PhoneNumber,Email,PasswordHash,Salt,DateRegistered,Role,IsEmailVerified)
            VALUES(@n,@p,@e,@h,@s,@d,@r,@v);";
        Add(cmd, "@n", fullName.Trim()); Add(cmd, "@p", phone.Trim());
        Add(cmd, "@e", email.Trim().ToLowerInvariant()); Add(cmd, "@h", hash); Add(cmd, "@s", salt);
        Add(cmd, "@d", DateTime.UtcNow.ToString("o")); Add(cmd, "@r", role); Add(cmd, "@v", verified ? 1 : 0);
        int id = InsertId(cmd);
        if (role == "Buyer") Execute("INSERT IGNORE INTO Buyers(BuyerId) VALUES(@id)", ("@id", id));
        if (role == "Dealer") Execute("INSERT IGNORE INTO Dealers(DealerId,DealershipName,City) VALUES(@id,@n,'Lahore')", ("@id", id), ("@n", fullName.Trim()));
        if (role == "Admin") Execute("INSERT IGNORE INTO Admins(AdminId,AdminLevel) VALUES(@id,'Moderator')", ("@id", id));
        // Random referral code (L2): sequential ANX-0001 was guessable.
        const string alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        string code;
        do {
            code = "ANX-" + new string(Enumerable.Range(0, 6)
                .Select(_ => alphabet[System.Security.Cryptography.RandomNumberGenerator.GetInt32(alphabet.Length)]).ToArray());
        } while (ScalarLong("SELECT COUNT(*) FROM Users WHERE ReferralCode=@c", ("@c", code)) > 0);
        Execute("UPDATE Users SET ReferralCode=@code WHERE UserId=@id",
            ("@code", code), ("@id", id));
        return id;
    }

    public bool EmailExists(string email)
        => ScalarLong("SELECT COUNT(*) FROM Users WHERE Email=@e", ("@e", email.Trim().ToLowerInvariant())) > 0;

    public UserRow? GetUserByEmail(string email)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT UserId,FullName,Email,PhoneNumber,PasswordHash,Salt,IsEmailVerified,Role,IsActive,COALESCE(NULLIF(Cnic,''),CnicMasked,''),IdentityStatus,COALESCE(ReferralCode,''),ReferredByUserId FROM Users WHERE Email=@e";
        Add(cmd, "@e", email.Trim().ToLowerInvariant());
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadUser(r) : null;
    }

    public UserRow? GetUserById(int id)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT UserId,FullName,Email,PhoneNumber,PasswordHash,Salt,IsEmailVerified,Role,IsActive,COALESCE(NULLIF(Cnic,''),CnicMasked,''),IdentityStatus,COALESCE(ReferralCode,''),ReferredByUserId FROM Users WHERE UserId=@id";
        Add(cmd, "@id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadUser(r) : null;
    }

    private static UserRow ReadUser(MySqlDataReader r) => new(
        I(r, 0), S(r, 1), S(r, 2), S(r, 3),
        S(r, 4), S(r, 5), I(r, 6) == 1, S(r, 7), I(r, 8) == 1,
        S(r, 9), S(r, 10), S(r, 11),
        r.IsDBNull(12) ? null : I(r, 12));

    // identity filter: "Pending" (needs Admin review), "Verified"
    // (already verified people, segregated list) or null = all users.
    public List<UserRow> ListUsers(int page = 1, int pageSize = 50, string search = null,
        string identity = null)
    {
        var list = new List<UserRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT UserId,FullName,Email,PhoneNumber,PasswordHash,Salt,IsEmailVerified,Role,IsActive,COALESCE(NULLIF(Cnic,''),CnicMasked,''),IdentityStatus,COALESCE(ReferralCode,''),ReferredByUserId FROM Users WHERE (@q='' OR FullName LIKE CONCAT('%',@q,'%') OR Email LIKE CONCAT('%',@q,'%')) AND (@identity='' OR IdentityStatus=@identity) ORDER BY UserId LIMIT @lim OFFSET @off";
        Add(cmd, "@q", (search ?? "").Replace("%","").Replace("_",""));
        Add(cmd, "@identity", identity is "Pending" or "Verified" ? identity : "");
        Add(cmd, "@lim", Math.Clamp(pageSize,1,50));
        Add(cmd, "@off", (Math.Max(1,page)-1) * Math.Clamp(pageSize,1,50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadUser(r));
        return list;
    }
    public long CountUsers(string identity = null) => ScalarLong(
        "SELECT COUNT(*) FROM Users WHERE (@identity='' OR IdentityStatus=@identity)",
        ("@identity", identity is "Pending" or "Verified" ? identity : ""));

    public void MarkEmailVerified(int userId)
        => Execute("UPDATE Users SET IsEmailVerified=1 WHERE UserId=@id", ("@id", userId));

    public void SetUserRole(int userId, string role)
    {
        Execute("UPDATE Users SET Role=@r WHERE UserId=@id", ("@r", role), ("@id", userId));
        if (role == "Admin") Execute("INSERT IGNORE INTO Admins(AdminId,AdminLevel) VALUES(@id,'Moderator')", ("@id", userId));
        // Preserve existing data: converted Buyer keeps Buyers row,
        // bookings, wishlist and history; Dealer row is added.
        if (role == "Dealer") Execute("INSERT IGNORE INTO Dealers(DealerId,DealershipName,City) VALUES(@id,(SELECT FullName FROM Users WHERE UserId=@id),'Lahore')", ("@id", userId));
        if (role == "Buyer" || role == "Dealer") Execute("INSERT IGNORE INTO Buyers(BuyerId) VALUES(@id)", ("@id", userId));
        Execute("DELETE FROM Sessions WHERE UserId=@id", ("@id", userId)); // role change = login again
    }

    public void SetUserActive(int userId, bool active)
    {
        Execute("UPDATE Users SET IsActive=@a WHERE UserId=@id", ("@a", active ? 1 : 0), ("@id", userId));
        if (!active) Execute("DELETE FROM Sessions WHERE UserId=@id", ("@id", userId));
    }

    // SaveOtp invalidates only the SAME attempt's old code. Another
    // attempt (for example an attacker's forgot-password request) can
    // never kill the victim's real code (H1/H7).
    public void SaveOtp(int userId, string otpHash, string purpose, DateTime expiryUtc,
        string attemptHash = null)
    {
        Execute(@"UPDATE OtpCodes SET IsUsed=1 WHERE UserId=@id AND Purpose=@p AND IsUsed=0
                AND COALESCE(AttemptId,'')=COALESCE(@a,'')",
            ("@id", userId), ("@p", purpose), ("@a", attemptHash));
        Execute("INSERT INTO OtpCodes(UserId,OtpHash,Purpose,ExpiryTime,Attempts,IsUsed,CreatedTime,AttemptId) VALUES(@id,@h,@p,@e,0,0,@c,@a)",
            ("@id", userId), ("@h", otpHash), ("@p", purpose), ("@e", expiryUtc.ToString("o")),
            ("@c", DateTime.UtcNow.ToString("o")), ("@a", attemptHash));
    }

    // Returns OK / WRONG / EXPIRED / TOO_MANY / NOT_FOUND.
    // ONE transaction with SELECT ... FOR UPDATE (H2): parallel wrong
    // guesses serialise on the OTP row, the counter cannot lose an
    // update, and at
    // most 3 guesses are ever compared against one code.
    public string CheckOtp(int userId, string otpHash, string purpose, string attemptHash = null)
    {
        return InTransaction((c, tx) =>
        {
            int otpId; string savedHash; DateTime expiry; int attempts;
            using (var cmd = c.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"SELECT OtpId,OtpHash,ExpiryTime,Attempts FROM OtpCodes
                    WHERE UserId=@id AND Purpose=@p AND IsUsed=0
                      AND COALESCE(AttemptId,'')=COALESCE(@a,'')
                    ORDER BY OtpId DESC LIMIT 1 FOR UPDATE";
                Add(cmd, "@id", userId); Add(cmd, "@p", purpose); Add(cmd, "@a", attemptHash);
                using var r = cmd.ExecuteReader();
                if (!r.Read()) return "NOT_FOUND";
                otpId = I(r, 0); savedHash = S(r, 1);
                expiry = ParseUtc(S(r, 2)); attempts = I(r, 3);
            }
            if (DateTime.UtcNow > expiry) return "EXPIRED";
            if (attempts >= 3) return "TOO_MANY";
            bool match = savedHash.Length == otpHash.Length &&
                System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.UTF8.GetBytes(savedHash),
                    System.Text.Encoding.UTF8.GetBytes(otpHash));
            if (!match)
            {
                Exec(c, tx, "UPDATE OtpCodes SET Attempts=Attempts+1 WHERE OtpId=@id AND Attempts<3",
                    ("@id", otpId));
                return attempts + 1 >= 3 ? "TOO_MANY" : "WRONG";
            }
            Exec(c, tx, "UPDATE OtpCodes SET IsUsed=1 WHERE OtpId=@id", ("@id", otpId));
            return "OK";
        });
    }

    // ---------------- Cars (Module 2) ----------------
    public int InsertCar(string make, string model, int year, decimal price, string colour, string type,
        string variant, string transmission, int engineCc, decimal discount, int deliveryDays,
        int mileageKm, string condition, string inspectionStatus, string fuelType = "Petrol", int seats = 5,
        string city = "", string priceSource = "", string priceDate = "", string features = "",
        string conditionNotes = "", int? ownerUserId = null,
        string approvalStatus = "Approved", bool isAvailable = true)
    {
        int newId = InTransaction((c, tx) =>
        {
            // Dealer quota rechecked INSIDE the write transaction:
            // parallel submissions cannot both pass the count check.
            if (ownerUserId != null && approvalStatus == "Pending")
            {
                LockRow(c, tx, "SELECT UserId FROM Users WHERE UserId=@u FOR UPDATE",
                    ("@u", ownerUserId.Value));
                if (Scalar(c, tx, @"SELECT COUNT(*) FROM Vehicles
                        WHERE OwnerUserId=@u AND ApprovalStatus='Pending'",
                        ("@u", ownerUserId.Value)) >= 10)
                    throw new InvalidOperationException(
                        "You already have 10 cars waiting for Admin approval. " +
                        "Wait for review before adding more.");
                if (Scalar(c, tx, "SELECT COUNT(*) FROM Vehicles WHERE OwnerUserId=@u",
                        ("@u", ownerUserId.Value)) >= 50)
                    throw new InvalidOperationException(
                        "Dealer car limit reached (50 cars). Contact Admin.");
            }
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO Vehicles(Make,Model,Year,BasePrice,Colour,IsAvailable,VehicleType,FuelType,Seats,City,PriceSource,PriceDate,Features,ConditionNotes,UpdatedDate,OwnerUserId,ApprovalStatus)
                VALUES(@mk,@md,@y,@p,@col,@avail,@t,@fuel,@seats,@city,@src,@pdate,@feat,@notes,@upd,@owner,@approval);";
            Add(cmd, "@mk", make); Add(cmd, "@md", model); Add(cmd, "@y", year);
            Add(cmd, "@p", (long)Math.Round(price)); Add(cmd, "@col", colour); Add(cmd, "@t", type);
            Add(cmd, "@fuel", fuelType); Add(cmd, "@seats", seats); Add(cmd, "@city", city ?? "");
            Add(cmd, "@src", priceSource ?? ""); Add(cmd, "@pdate", priceDate ?? "");
            Add(cmd, "@feat", features ?? ""); Add(cmd, "@notes", conditionNotes ?? "");
            Add(cmd, "@upd", DateTime.UtcNow.ToString("o"));
            Add(cmd, "@avail", isAvailable ? 1 : 0); Add(cmd, "@owner", ownerUserId);
            Add(cmd, "@approval", approvalStatus);
            int id = InsertId(cmd);
            if (type == "Used")
            {
                Exec(c, tx, "INSERT INTO UsedCars(VehicleId,MileageKm,`Condition`,InspectionStatus) VALUES(@id,@km,@cond,@insp)",
                    ("@id", id), ("@km", mileageKm), ("@cond", condition), ("@insp", inspectionStatus));
                // Used cars also need variant/transmission/cc for search/compare.
                Exec(c, tx, "INSERT INTO NewCars(VehicleId,Variant,Transmission,EngineCapacityCc,GroupDiscountPercent,EstimatedDeliveryDays) VALUES(@id,@v,@tr,@cc,@d,@days)",
                    ("@id", id), ("@v", variant), ("@tr", transmission), ("@cc", engineCc), ("@d", (double)discount), ("@days", deliveryDays));
            }
            else
                Exec(c, tx, "INSERT INTO NewCars(VehicleId,Variant,Transmission,EngineCapacityCc,GroupDiscountPercent,EstimatedDeliveryDays) VALUES(@id,@v,@tr,@cc,@d,@days)",
                    ("@id", id), ("@v", variant), ("@tr", transmission), ("@cc", engineCc), ("@d", (double)discount), ("@days", deliveryDays));
            return id;
        });
        return newId;
    }

    // Car search is a parameterized LIKE on Make/Model/Variant
    // (utf8mb4_unicode_ci = case-insensitive). The catalogue is small;
    // no separate full-text index table to keep in sync.

    private const string CarSelect = @"SELECT v.VehicleId,v.Make,v.Model,v.Year,v.BasePrice,COALESCE(v.Colour,''),v.IsAvailable,v.VehicleType,
            COALESCE(n.Variant,''),COALESCE(n.Transmission,''),COALESCE(n.EngineCapacityCc,0),
            COALESCE(n.GroupDiscountPercent,0),COALESCE(n.EstimatedDeliveryDays,0),
            COALESCE(u.MileageKm,0),COALESCE(u.`Condition`,''),COALESCE(u.InspectionStatus,''),v.FuelType,v.Seats,
            COALESCE(v.City,''),COALESCE(v.PriceSource,''),COALESCE(v.PriceDate,''),COALESCE(v.Features,''),
            COALESCE(v.ConditionNotes,''),COALESCE((SELECT ImageId FROM CarImages WHERE VehicleId=v.VehicleId ORDER BY IsMain DESC,SortOrder,ImageId LIMIT 1),0),
            v.OwnerUserId,COALESCE(v.ApprovalStatus,'Approved'),COALESCE(own.FullName,''),
            EXISTS(SELECT 1 FROM FavouriteCars f WHERE f.VehicleId=v.VehicleId AND f.UserId=@favUser)
            FROM Vehicles v LEFT JOIN NewCars n ON n.VehicleId=v.VehicleId
            LEFT JOIN UsedCars u ON u.VehicleId=v.VehicleId
            LEFT JOIN Users own ON own.UserId=v.OwnerUserId ";
    private static CarRow ReadCar(MySqlDataReader r) => new(
        I(r, 0), S(r, 1), S(r, 2), I(r, 3),
        (decimal)D(r, 4), S(r, 5), I(r, 6) == 1, S(r, 7),
        S(r, 8), S(r, 9), I(r, 10), (decimal)D(r, 11),
        I(r, 12), I(r, 13), S(r, 14), S(r, 15), S(r, 16),
        I(r, 17), S(r, 18), S(r, 19), S(r, 20), S(r, 21),
        S(r, 22), I(r, 23),
        r.IsDBNull(24) ? null : I(r, 24), S(r, 25), S(r, 26),
        I(r, 27) == 1);

    public List<CarRow> ListCars(string? search, string? type, string make = null,
        string fuel = null, string transmission = null, decimal? minPrice = null,
        decimal? maxPrice = null, int? minYear = null, int? maxYear = null,
        string sort = null, int page = 1, int pageSize = 50, bool includeUnavailable = false,
        int favUserId = 0)
    {
        if (search != null && search.Length > 100) search = search.Substring(0, 100);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        string order = sort switch
        {
            "priceAsc" => "v.BasePrice ASC", "priceDesc" => "v.BasePrice DESC",
            "yearDesc" => "v.Year DESC, v.BasePrice ASC",
            "savingDesc" => "COALESCE(n.GroupDiscountPercent,0) DESC, v.BasePrice ASC",
            _ => "v.VehicleId DESC"
        };
        var list = new List<CarRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = CarSelect + @"
            WHERE (@all=1 OR (v.IsAvailable=1 AND COALESCE(v.ApprovalStatus,'Approved')='Approved'))
              AND (@type='' OR v.VehicleType=@type)
              AND (@make='' OR v.Make=@make)
              AND (@fuel='' OR v.FuelType=@fuel)
              AND (@trans='' OR COALESCE(n.Transmission,'')=@trans)
              AND (@minP IS NULL OR v.BasePrice>=@minP)
              AND (@maxP IS NULL OR v.BasePrice<=@maxP)
              AND (@minY IS NULL OR v.Year>=@minY)
              AND (@maxY IS NULL OR v.Year<=@maxY)
              AND (@q='' OR CONCAT(v.Make,' ',v.Model,' ',COALESCE(n.Variant,'')) LIKE CONCAT('%',@q,'%'))
            ORDER BY " + order + " LIMIT @lim OFFSET @off";
        Add(cmd, "@all", includeUnavailable ? 1 : 0);
        Add(cmd, "@type", type ?? ""); Add(cmd, "@make", make ?? "");
        Add(cmd, "@fuel", fuel ?? ""); Add(cmd, "@trans", transmission ?? "");
        Add(cmd, "@minP", minPrice.HasValue ? (long)minPrice.Value : null);
        Add(cmd, "@maxP", maxPrice.HasValue ? (long)maxPrice.Value : null);
        Add(cmd, "@minY", minYear); Add(cmd, "@maxY", maxYear);
        string cleanQ = (search ?? "").Replace("%", "").Replace("_", "").Trim();
        Add(cmd, "@q", cleanQ);
        Add(cmd, "@favUser", favUserId);
        Add(cmd, "@lim", pageSize); Add(cmd, "@off", (page - 1) * pageSize);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadCar(r));
        return list;
    }
    public long CountCars(string search, string type)
        => ScalarLong("SELECT COUNT(*) FROM Vehicles WHERE IsAvailable=1 AND COALESCE(ApprovalStatus,'Approved')='Approved' AND (@type='' OR VehicleType=@type) AND (@q='' OR CONCAT(Make,' ',Model) LIKE CONCAT('%',@q,'%'))",
            ("@type", type ?? ""), ("@q", (search ?? "").Replace("%","").Replace("_","")));

    // ---------------- Deals, Bookings, Tokens (Modules 3-4) ----------------
    public int InsertDeal(int vehicleId, int? dealerId, int targetGroupSize, string deadline, decimal discount)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        // Snapshot price + name at creation (H3): later car edits can
        // never reprice this live deal.
        cmd.CommandText = @"INSERT INTO GroupDeals(VehicleId,DealerId,TargetGroupSize,Status,CreatedDate,DeadlineDate,DiscountPercent,CommissionPercent,SnapshotBasePrice,SnapshotCarName)
            VALUES(@v,@d,@t,'Open',@c,@dl,@disc,1,
              (SELECT BasePrice FROM Vehicles WHERE VehicleId=@v),
              (SELECT CONCAT(Make,' ',Model) FROM Vehicles WHERE VehicleId=@v));
            ";
        Add(cmd, "@v", vehicleId); Add(cmd, "@d", dealerId); Add(cmd, "@t", targetGroupSize);
        Add(cmd, "@c", DateTime.UtcNow.ToString("o")); Add(cmd, "@dl", deadline); Add(cmd, "@disc", (double)discount);
        int id = InsertId(cmd);
        Execute("INSERT IGNORE INTO Negotiations(DealId,Status,LastUpdated) VALUES(@id,'In Progress',@d)",
            ("@id", id), ("@d", DateTime.UtcNow.ToString("o")));
        return id;
    }

    private const string DealSelect = @"SELECT d.DealId,d.VehicleId,COALESCE(d.SnapshotCarName,CONCAT(v.Make,' ',v.Model)),COALESCE(d.SnapshotBasePrice,v.BasePrice),
        d.DealerId,COALESCE((SELECT DealershipName FROM Dealers WHERE DealerId=d.DealerId),'To be assigned'),
        d.TargetGroupSize,(SELECT COUNT(*) FROM Bookings b WHERE b.DealId=d.DealId AND b.Status<>'Cancelled'),
        d.Status,d.DeadlineDate,d.NegotiatedPrice,d.DiscountPercent,d.CommissionPercent,v.Make,v.Model,COALESCE(n.Variant,''),v.Year,COALESCE(n.EngineCapacityCc,0),COALESCE(n.Transmission,''),v.FuelType,v.Seats,COALESCE((SELECT ImageId FROM CarImages WHERE VehicleId=v.VehicleId ORDER BY IsMain DESC,SortOrder,ImageId LIMIT 1),0),COALESCE(v.City,''),v.VehicleType,
        EXISTS(SELECT 1 FROM Wishlist w WHERE w.DealId=d.DealId AND w.UserId=@wishUser)
        FROM GroupDeals d JOIN Vehicles v ON v.VehicleId=d.VehicleId
        LEFT JOIN NewCars n ON n.VehicleId=v.VehicleId";

    private static DealRow ReadDeal(MySqlDataReader r) => new(
        I(r, 0), I(r, 1), S(r, 2).Trim(), (decimal)D(r, 3),
        r.IsDBNull(4) ? null : I(r, 4), S(r, 5), I(r, 6), I(r, 7),
        S(r, 8), S(r, 9), r.IsDBNull(10) ? null : (decimal)D(r, 10),
        (decimal)D(r, 11), (decimal)D(r, 12), S(r, 13), S(r, 14),
        S(r, 15), I(r, 16), I(r, 17), S(r, 18), S(r, 19), I(r, 20), I(r, 21), S(r, 22), S(r, 23), I(r, 24) == 1);

    public List<DealRow> ListDeals(string search = null, string sort = null,
        int page = 1, int pageSize = 50, int wishUserId = 0)
    {
        if (search != null && search.Length > 100) search = search.Substring(0, 100);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        string order = sort switch
        {
            "deadline" => "d.DeadlineDate ASC",
            "savingDesc" => "(COALESCE(d.SnapshotBasePrice,v.BasePrice)-COALESCE(d.NegotiatedPrice,COALESCE(d.SnapshotBasePrice,v.BasePrice)*(1-d.DiscountPercent/100.0))) DESC",
            "priceAsc" => "COALESCE(d.NegotiatedPrice,COALESCE(d.SnapshotBasePrice,v.BasePrice)) ASC",
            "seatsLeft" => "(d.TargetGroupSize-(SELECT COUNT(*) FROM Bookings b WHERE b.DealId=d.DealId AND b.Status<>'Cancelled')) ASC",
            _ => "d.DealId DESC"
        };
        var list = new List<DealRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = DealSelect +
            " WHERE (@q='' OR CONCAT(v.Make,' ',v.Model) LIKE CONCAT('%',@q,'%')) ORDER BY " + order +
            " LIMIT @lim OFFSET @off";
        Add(cmd, "@q", (search ?? "").Replace("%","").Replace("_",""));
        Add(cmd, "@wishUser", wishUserId);
        Add(cmd, "@lim", pageSize); Add(cmd, "@off", (page - 1) * pageSize);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadDeal(r));
        return list;
    }

    public DealRow? GetDeal(int dealId, int wishUserId = 0)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = DealSelect + " WHERE d.DealId=@id";
        Add(cmd, "@id", dealId); Add(cmd, "@wishUser", wishUserId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadDeal(r) : null;
    }

    public void SetDealStatus(int dealId, string status)
        => Execute("UPDATE GroupDeals SET Status=@s WHERE DealId=@id", ("@s", status), ("@id", dealId));

    public void CancelDealWithRefunds(int dealId)
    {
        InTransaction((c, tx) =>
        {
            Exec(c, tx, "UPDATE GroupDeals SET Status='Cancelled' WHERE DealId=@id", ("@id", dealId));
            // Held money -> refund request (Requested). Pending -> cancelled, no money moved.
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = @"SELECT b.BookingId,b.BuyerId,t.Status FROM Bookings b
                LEFT JOIN Tokens t ON t.BookingId=b.BookingId
                WHERE b.DealId=@id AND b.Status<>'Cancelled'";
            Add(cmd, "@id", dealId);
            var rows = new List<(int, int, string)>();
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add((I(r, 0), I(r, 1), r.IsDBNull(2) ? "" : S(r, 2)));
            foreach (var (bookingId, buyerId, tokenStatus) in rows)
            {
                Exec(c, tx, "UPDATE Bookings SET Status='Cancelled',UpdatedDate=@d WHERE BookingId=@id",
                    ("@d", DateTime.UtcNow.ToString("o")), ("@id", bookingId));
                if (tokenStatus == "Held")
                {
                    Exec(c, tx, "UPDATE Tokens SET Status='RefundRequested' WHERE BookingId=@id", ("@id", bookingId));
                    Exec(c, tx, @"INSERT IGNORE INTO RefundRequests(BookingId,UserId,Reason,Status,RequestedDate)
                        VALUES(@b,@u,'Admin cancelled the deal','Requested',@d)",
                        ("@b", bookingId), ("@u", buyerId), ("@d", DateTime.UtcNow.ToString("o")));
                }
                else if (tokenStatus == "TokenPending")
                    Exec(c, tx, "UPDATE Tokens SET Status='Cancelled' WHERE BookingId=@id", ("@id", bookingId));
                Exec(c, tx, @"INSERT INTO Notifications(UserId,Message,Type,SentDate,IsRead,RelatedDealId,RelatedBookingId)
                    VALUES(@u,@m,'DealUpdate',@d,0,@deal,@b)",
                    ("@u", buyerId), ("@deal", dealId), ("@b", bookingId), ("@d", DateTime.UtcNow.ToString("o")),
                    ("@m", tokenStatus == "Held"
                        ? "This group deal was cancelled by Admin. Your verified token refund is Requested. Add bank details in Bookings if asked."
                        : "This group deal was cancelled by Admin. Your seat reservation is cancelled. No verified token money was held."));
            }
        });
    }

    // ONE transaction: check seat + duplicate + insert Booking(TokenPending)
    // + Token(TokenPending) + Payment(PendingVerification). NO receipt and
    // NO Completed payment: no money has been verified yet.
    public int JoinDeal(int buyerId, int dealId, decimal tokenAmount)
    {
        return InTransaction((c, tx) =>
        {
            string status; string deadline; long target; long joined;
            using (var cmd = c.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = @"SELECT d.Status,d.DeadlineDate,d.TargetGroupSize,
                    (SELECT COUNT(*) FROM Bookings WHERE DealId=@id AND Status<>'Cancelled'
                        AND NOT (Status='TokenPending' AND COALESCE(TokenDeadline,'')<>''
                                 AND TokenDeadline<@now)),
                    COALESCE(v.ApprovalStatus,'Approved'),v.IsAvailable
                    FROM GroupDeals d JOIN Vehicles v ON v.VehicleId=d.VehicleId
                    WHERE d.DealId=@id FOR UPDATE";
                // FOR UPDATE locks the deal row: two buyers racing for
                // the last seat serialise here, the second re-counts
                // after the first commits and sees the group full.
                Add(cmd, "@id", dealId);
                Add(cmd, "@now", DateTime.UtcNow.ToString("o"));
                using var r = cmd.ExecuteReader();
                if (!r.Read()) throw new InvalidOperationException("Deal not found.");
                status = S(r, 0); deadline = S(r, 1);
                target = L(r, 2); joined = L(r, 3);
                // H3: a hidden/pending car can never take new joiners,
                // even when an old deal for it is still Open.
                if (S(r, 4) != "Approved" || I(r, 5) != 1)
                    throw new InvalidOperationException(
                        "This car is not approved/visible right now. Joining is paused.");
            }
            if (status is "Cancelled" or "Closed" or "PriceLocked")
                throw new InvalidOperationException("This deal is " + status + ". Joining is closed.");
            if (DateTime.TryParse(deadline, out var dl) && dl.Date < DateTime.UtcNow.Date)
                throw new InvalidOperationException("This deal deadline has passed. Joining is closed.");
            if (Scalar(c, tx, "SELECT COUNT(*) FROM Bookings WHERE BuyerId=@b AND DealId=@d AND Status<>'Cancelled'",
                    ("@b", buyerId), ("@d", dealId)) > 0)
                throw new InvalidOperationException("You have already joined this deal.");
            if (joined >= target)
                throw new InvalidOperationException("This group is already full.");
            long bookingId;
            using (var cmd = c.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "INSERT INTO Bookings(BuyerId,DealId,BookingDate,Status,UpdatedDate,TokenDeadline) VALUES(@b,@d,@date,'TokenPending',@date,@tokenDeadline);";
                Add(cmd, "@b", buyerId); Add(cmd, "@d", dealId); Add(cmd, "@date", DateTime.UtcNow.ToString("o"));
                Add(cmd, "@tokenDeadline", DateTime.UtcNow.AddHours(48).ToString("o"));
                bookingId = InsertId(cmd);
            }
            Exec(c, tx, "INSERT INTO Tokens(BookingId,Amount,PaymentDate,Status) VALUES(@b,@a,NULL,'TokenPending')",
                ("@b", bookingId), ("@a", (long)tokenAmount));
            Exec(c, tx, @"INSERT INTO Payments(BookingId,Amount,PaymentDate,Status,PaymentType,ReceivedBy)
                VALUES(@b,@a,NULL,'PendingVerification','Token',NULL)",
                ("@b", bookingId), ("@a", (long)tokenAmount));
            return (int)bookingId;
        });
    }

    public bool HasActiveBooking(int buyerId, int dealId)
        => ScalarLong("SELECT COUNT(*) FROM Bookings WHERE BuyerId=@b AND DealId=@d AND Status<>'Cancelled'",
            ("@b", buyerId), ("@d", dealId)) > 0;

    private const string BookingSelect = @"SELECT b.BookingId,b.BuyerId,u.FullName,b.DealId,CONCAT(v.Make,' ',v.Model),
        b.BookingDate,b.Status,COALESCE(t.Amount,0),COALESCE(t.Status,''),COALESCE(t.TokenId,0),b.DeliveryStage,
        COALESCE((SELECT p.Status FROM PaymentProofs p
            WHERE p.BookingId=b.BookingId AND p.Purpose=IF(b.Status='PayOrderPending','PayOrder','Token')
            ORDER BY (p.Status='Pending') DESC, p.ProofId DESC LIMIT 1),'')
        FROM Bookings b JOIN Users u ON u.UserId=b.BuyerId
        JOIN GroupDeals d ON d.DealId=b.DealId JOIN Vehicles v ON v.VehicleId=d.VehicleId
        LEFT JOIN Tokens t ON t.BookingId=b.BookingId";

    private static BookingRow ReadBooking(MySqlDataReader r) => new(
        I(r, 0), I(r, 1), S(r, 2), I(r, 3), S(r, 4),
        S(r, 5), S(r, 6), (decimal)D(r, 7), S(r, 8), I(r, 9), S(r, 10), S(r, 11));

    public List<BookingRow> ListBookingsForBuyer(int buyerId, int page = 1, int pageSize = 50)
    {
        var list = new List<BookingRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = BookingSelect + " WHERE b.BuyerId=@id ORDER BY b.BookingId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@id", buyerId); Add(cmd, "@lim", Math.Clamp(pageSize,1,50));
        Add(cmd, "@off", (Math.Max(1,page)-1) * Math.Clamp(pageSize,1,50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadBooking(r));
        return list;
    }

    public List<BookingRow> ListAllBookings(int page = 1, int pageSize = 50,
        string status = null)
    {
        var list = new List<BookingRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = BookingSelect +
            " WHERE (@status='' OR b.Status=@status) ORDER BY b.BookingId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@status", status ?? "");
        Add(cmd, "@lim", Math.Clamp(pageSize,1,50));
        Add(cmd, "@off", (Math.Max(1,page)-1) * Math.Clamp(pageSize,1,50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadBooking(r));
        return list;
    }
    public long CountAllBookings() => ScalarLong("SELECT COUNT(*) FROM Bookings");

    public BookingRow? GetBooking(int bookingId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = BookingSelect + " WHERE b.BookingId=@id";
        Add(cmd, "@id", bookingId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadBooking(r) : null;
    }

    // Admin confirms a buyer's join directly (payment-proof upload is
    // temporarily removed). Honest states: Booking -> Confirmed, but
    // Token stays TokenPending and Payment stays PendingVerification.
    // NO money is marked paid/held and NO receipt is issued.
    // Idempotent: confirming an already Confirmed booking changes
    // nothing and returns "AlreadyConfirmed".
    public string AdminConfirmBooking(int bookingId)
    {
        return InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT BookingId FROM Bookings WHERE BookingId=@id FOR UPDATE",
                ("@id", bookingId));
            string status = Convert.ToString(ScalarText(c, tx,
                "SELECT Status FROM Bookings WHERE BookingId=@id",
                ("@id", bookingId)) ?? "");
            if (status == "") throw new InvalidOperationException("Booking not found.");
            if (status == "Confirmed") return "AlreadyConfirmed";
            if (status != "TokenPending")
                throw new InvalidOperationException(
                    "Only a TokenPending join can be confirmed. Current status: " + status + ".");
            Exec(c, tx, @"UPDATE Bookings SET Status='Confirmed',TokenDeadline=NULL,
                UpdatedDate=@d WHERE BookingId=@id AND Status='TokenPending'",
                ("@d", DateTime.UtcNow.ToString("o")), ("@id", bookingId));
            return "Confirmed";
        });
    }

    // Returns refundId, or 0 when no verified money was held (pending only).
    public int CancelBookingWithRefund(int bookingId, string bankName = null,
        string accountTitle = null, string accountNumber = null, bool force = false)
        => InTransaction((c, tx) => CancelBookingWithRefundTx(
            c, tx, bookingId, bankName, accountTitle, accountNumber, force));

    // Transaction core so callers (cancellation review) can commit or
    // roll back the booking cancel + refund together with their own rows.
    internal int CancelBookingWithRefundTx(MySqlConnection c, MySqlTransaction tx,
        int bookingId, string bankName = null, string accountTitle = null,
        string accountNumber = null, bool force = false)
    {
            LockRow(c, tx, "SELECT BookingId FROM Bookings WHERE BookingId=@id FOR UPDATE",
                ("@id", bookingId));
            if (!force)
            {
                // H5 state guard inside the transaction (race-safe): buyer
                // self-cancel only before price lock / pay-order / delivery.
                string state = Convert.ToString(ScalarText(c, tx,
                    @"SELECT CONCAT(b.Status,'|',d.Status,'|',b.DeliveryStage)
                      FROM Bookings b JOIN GroupDeals d ON d.DealId=b.DealId
                      WHERE b.BookingId=@id", ("@id", bookingId)) ?? "");
                var parts = state.Split('|');
                if (parts.Length == 3 && (parts[0] is "Confirmed" or "PayOrderPending" ||
                        parts[1] == "PriceLocked" || parts[2] != "Booked"))
                    throw new InvalidOperationException(
                        "This booking cannot be cancelled directly after price lock/pay order. " +
                        "A cancellation request was sent to Admin instead.");
            }
            string tokenStatus = "";
            using (var cmd = c.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "SELECT COALESCE((SELECT Status FROM Tokens WHERE BookingId=@id),'')";
                Add(cmd, "@id", bookingId);
                tokenStatus = Convert.ToString(cmd.ExecuteScalar() ?? "");
            }
            Exec(c, tx, "UPDATE Bookings SET Status='Cancelled',UpdatedDate=@d WHERE BookingId=@id AND Status<>'Cancelled'",
                ("@d", DateTime.UtcNow.ToString("o")), ("@id", bookingId));
            if (tokenStatus == "TokenPending")
            {
                Exec(c, tx, "UPDATE Tokens SET Status='Cancelled' WHERE BookingId=@id", ("@id", bookingId));
                Exec(c, tx, "UPDATE Payments SET Status='Rejected' WHERE BookingId=@id AND PaymentType='Token' AND Status='PendingVerification'",
                    ("@id", bookingId));
                return 0;
            }
            if (tokenStatus != "Held") return 0;
            Exec(c, tx, "UPDATE Tokens SET Status='RefundRequested' WHERE BookingId=@id", ("@id", bookingId));
            long buyerId = Scalar(c, tx, "SELECT BuyerId FROM Bookings WHERE BookingId=@id", ("@id", bookingId));
            using var ins = c.CreateCommand(); ins.Transaction = tx;
            ins.CommandText = @"INSERT INTO RefundRequests(BookingId,UserId,Reason,Status,RequestedDate,BankName,AccountTitle,AccountNumber)
                VALUES(@b,@u,'Buyer cancelled booking','Requested',@d,@bank,@title,@acct);";
            Add(ins, "@b", bookingId); Add(ins, "@u", buyerId); Add(ins, "@d", DateTime.UtcNow.ToString("o"));
            Add(ins, "@bank", InputGuard.Clean(bankName, 80));
            Add(ins, "@title", InputGuard.Clean(accountTitle, 80));
            Add(ins, "@acct", HashPepper.EncryptField((accountNumber ?? "").Trim()));
            return InsertId(ins);
    }

    public ReceiptRow? GetReceiptForBooking(int bookingId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT r.ReceiptId,r.PaymentId,r.ReceiptNumber,r.IssuedDate,r.Amount,COALESCE(r.IssuedTo,''),p.PaymentType
            FROM Receipts r JOIN Payments p ON p.PaymentId=r.PaymentId
            WHERE p.BookingId=@id AND p.Status='Completed' ORDER BY r.ReceiptId DESC LIMIT 1";
        Add(cmd, "@id", bookingId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? new ReceiptRow(I(r, 0), I(r, 1), S(r, 2),
            S(r, 3), (decimal)D(r, 4), S(r, 5), S(r, 6)) : null;
    }

    public int InsertPayOrderPayment(int bookingId, decimal amount, string payOrderNumber,
        string bankName, string branch, string payableTo)
    {
        return InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT BookingId FROM Bookings WHERE BookingId=@id FOR UPDATE",
                ("@id", bookingId));
            // One pending pay-order per booking: a new record replaces the
            // old pending one and its pending proofs, in this transaction.
            Exec(c, tx, @"UPDATE PaymentProofs SET Status='Rejected',
                    AdminNote='Replaced by a newer pay-order record'
                WHERE BookingId=@b AND Purpose='PayOrder' AND Status='Pending'",
                ("@b", bookingId));
            Exec(c, tx, @"UPDATE Payments SET Status='Rejected' WHERE BookingId=@b
                AND PaymentType='PayOrder' AND Status='PendingVerification'",
                ("@b", bookingId));
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO Payments(BookingId,Amount,PaymentDate,Status,PaymentType,PayOrderNumber,BankName,Branch,PayOrderDate,PayableTo)
                VALUES(@b,@a,NULL,'PendingVerification','PayOrder',@po,@bank,@br,@d,@to);";
            Add(cmd, "@b", bookingId); Add(cmd, "@a", (long)Math.Round(amount));
            Add(cmd, "@d", DateTime.UtcNow.ToString("o")); Add(cmd, "@po", payOrderNumber);
            Add(cmd, "@bank", bankName); Add(cmd, "@br", branch); Add(cmd, "@to", payableTo);
            int paymentId = InsertId(cmd);
            Exec(c, tx, "UPDATE Bookings SET Status='PayOrderPending',UpdatedDate=@d WHERE BookingId=@id AND Status<>'Cancelled'",
                ("@d", DateTime.UtcNow.ToString("o")), ("@id", bookingId));
            return paymentId;
        });
    }

    // ---------------- Quotes & Negotiation (Module 5) ----------------
    public int InsertQuote(int dealerId, int dealId, decimal quotedPrice, decimal discount,
        string validUntil, int deliveryDays, string notes)
    {
        Execute("INSERT IGNORE INTO Negotiations(DealId,Status,LastUpdated) VALUES(@id,'In Progress',@d)",
            ("@id", dealId), ("@d", DateTime.UtcNow.ToString("o")));
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"INSERT INTO Quotes(DealerId,DealId,QuotedPrice,DiscountPercent,ValidUntil,DeliveryDays,Notes,Status)
            VALUES(@dealer,@deal,@price,@disc,@valid,@days,@notes,'Pending');";
        Add(cmd, "@dealer", dealerId); Add(cmd, "@deal", dealId); Add(cmd, "@price", (double)quotedPrice);
        Add(cmd, "@disc", (double)discount); Add(cmd, "@valid", validUntil);
        Add(cmd, "@days", deliveryDays); Add(cmd, "@notes", InputGuard.Clean(notes, 500));
        return InsertId(cmd);
    }

    public List<QuoteRow> ListQuotes(int? dealId, int page = 1, int pageSize = 50)
    {
        var list = new List<QuoteRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT q.QuoteId,q.DealerId,COALESCE((SELECT DealershipName FROM Dealers WHERE DealerId=q.DealerId),u.FullName),
            q.DealId,CONCAT(v.Make,' ',v.Model),q.QuotedPrice,q.DiscountPercent,q.ValidUntil,q.DeliveryDays,COALESCE(q.Notes,''),q.Status
            FROM Quotes q JOIN Users u ON u.UserId=q.DealerId
            JOIN GroupDeals d ON d.DealId=q.DealId JOIN Vehicles v ON v.VehicleId=d.VehicleId
            WHERE (@deal IS NULL OR q.DealId=@deal) ORDER BY q.QuotedPrice ASC
            LIMIT @lim OFFSET @off";
        Add(cmd, "@deal", dealId);
        Add(cmd, "@lim", Math.Clamp(pageSize, 1, 50));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 50));
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new QuoteRow(I(r, 0), I(r, 1), S(r, 2), I(r, 3),
                S(r, 4), (decimal)D(r, 5), (decimal)D(r, 6), S(r, 7),
                I(r, 8), S(r, 9), S(r, 10)));
        return list;
    }

    public QuoteRow? GetQuote(int quoteId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT q.QuoteId,q.DealerId,COALESCE((SELECT DealershipName FROM Dealers WHERE DealerId=q.DealerId),u.FullName),
            q.DealId,CONCAT(v.Make,' ',v.Model),q.QuotedPrice,q.DiscountPercent,q.ValidUntil,q.DeliveryDays,COALESCE(q.Notes,''),q.Status
            FROM Quotes q JOIN Users u ON u.UserId=q.DealerId
            JOIN GroupDeals d ON d.DealId=q.DealId JOIN Vehicles v ON v.VehicleId=d.VehicleId
            WHERE q.QuoteId=@id";
        Add(cmd, "@id", quoteId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? new QuoteRow(I(r, 0), I(r, 1), S(r, 2), I(r, 3),
            S(r, 4), (decimal)D(r, 5), (decimal)D(r, 6), S(r, 7),
            I(r, 8), S(r, 9), S(r, 10)) : null;
    }

    public void AcceptQuote(QuoteRow quote)
    {
        InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT DealId FROM GroupDeals WHERE DealId=@id FOR UPDATE",
                ("@id", quote.DealId));
            Exec(c, tx, "UPDATE Quotes SET Status='Rejected' WHERE DealId=@d AND Status='Pending' AND QuoteId<>@id",
                ("@d", quote.DealId), ("@id", quote.QuoteId));
            Exec(c, tx, "UPDATE Quotes SET Status='Accepted' WHERE QuoteId=@id AND Status='Pending'", ("@id", quote.QuoteId));
            Exec(c, tx, "UPDATE GroupDeals SET NegotiatedPrice=@p,DiscountPercent=@disc,DealerId=@dealer,Status='PriceLocked' WHERE DealId=@d",
                ("@p", (long)Math.Round(quote.QuotedPrice)), ("@disc", (double)quote.DiscountPercent),
                ("@dealer", quote.DealerId), ("@d", quote.DealId));
            Exec(c, tx, "UPDATE Negotiations SET Status='Agreed',LastUpdated=@d WHERE DealId=@id",
                ("@d", DateTime.UtcNow.ToString("o")), ("@id", quote.DealId));
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = "SELECT BuyerId,BookingId FROM Bookings WHERE DealId=@d AND Status<>'Cancelled'";
            Add(cmd, "@d", quote.DealId);
            var rows = new List<(int,int)>();
            using (var r = cmd.ExecuteReader()) while (r.Read()) rows.Add((I(r, 0), I(r, 1)));
            foreach (var (buyerId, bookingId) in rows)
                Exec(c, tx, @"INSERT INTO Notifications(UserId,Message,Type,SentDate,IsRead,RelatedDealId,RelatedBookingId)
                    VALUES(@u,@m,'DealUpdate',@d,0,@deal,@b)",
                    ("@u", buyerId), ("@deal", quote.DealId), ("@b", bookingId),
                    ("@d", DateTime.UtcNow.ToString("o")),
                    ("@m", "Price locked for " + quote.CarName + ": PKR " + quote.QuotedPrice.ToString("N0") + " per car."));
        });
    }

    // ---------------- Notifications (Module 7) ----------------
    public void Notify(int userId, string message, string type, int? dealId = null, int? bookingId = null)
        => Execute("INSERT INTO Notifications(UserId,Message,Type,SentDate,IsRead,RelatedDealId,RelatedBookingId) VALUES(@id,@m,@t,@d,0,@deal,@book)",
            ("@id", userId), ("@m", message), ("@t", type), ("@d", DateTime.UtcNow.ToString("o")),
            ("@deal", dealId), ("@book", bookingId));

    public List<NotificationRow> ListNotifications(int userId, int page = 1, int pageSize = 50)
    {
        var list = new List<NotificationRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT NotificationId,Message,Type,SentDate,IsRead,RelatedDealId,RelatedBookingId FROM Notifications WHERE UserId=@id ORDER BY NotificationId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@id", userId); Add(cmd, "@lim", Math.Clamp(pageSize,1,50));
        Add(cmd, "@off", (Math.Max(1,page)-1) * Math.Clamp(pageSize,1,50));
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new NotificationRow(I(r, 0), S(r, 1), S(r, 2), S(r, 3),
                I(r, 4) == 1, r.IsDBNull(5) ? null : I(r, 5),
                r.IsDBNull(6) ? null : I(r, 6)));
        return list;
    }

    public void MarkNotificationRead(int notificationId, int userId)
        => Execute("UPDATE Notifications SET IsRead=1 WHERE NotificationId=@id AND UserId=@u",
            ("@id", notificationId), ("@u", userId));

    // ---------------- Admin dashboard (Module 8) ----------------
    public StatsRow GetStats()
    {
        // One query instead of five connection opens (P-Med-2).
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT
            (SELECT COUNT(*) FROM Users),
            (SELECT COUNT(*) FROM GroupDeals WHERE Status NOT IN ('Cancelled','Closed')),
            (SELECT COUNT(*) FROM Bookings WHERE Status<>'Cancelled'),
            (SELECT COALESCE(SUM(Amount),0) FROM Tokens WHERE Status='Held'),
            (SELECT COALESCE(SUM(COALESCE(d.SnapshotBasePrice,v.BasePrice) * d.CommissionPercent / 100.0),0)
                FROM Bookings b JOIN GroupDeals d ON d.DealId=b.DealId
                JOIN Vehicles v ON v.VehicleId=d.VehicleId WHERE b.Status<>'Cancelled')";
        using var r = cmd.ExecuteReader();
        r.Read();
        return new StatsRow(I(r, 0), I(r, 1), I(r, 2),
            (decimal)D(r, 3), (decimal)D(r, 4));
    }

    // ---------------- Extra mobile helpers ----------------
    public CarRow GetCar(int vehicleId, int favUserId = 0)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = CarSelect + " WHERE v.VehicleId=@id";
        Add(cmd, "@id", vehicleId); Add(cmd, "@favUser", favUserId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadCar(r) : null;
    }

    public void MarkAllNotificationsRead(int userId)
        => Execute("UPDATE Notifications SET IsRead=1 WHERE UserId=@id", ("@id", userId));

    public int UnreadNotificationCount(int userId)
        => (int)ScalarLong("SELECT COUNT(*) FROM Notifications WHERE UserId=@id AND IsRead=0", ("@id", userId));

    // Admin verify: email verified + role table verified flag.
    public void VerifyUserAccount(int userId)
    {
        Execute("UPDATE Users SET IsEmailVerified=1 WHERE UserId=@id", ("@id", userId));
        Execute("UPDATE Buyers SET IsVerified=1,VerifiedOn=@d WHERE BuyerId=@id", ("@d", DateTime.UtcNow.ToString("o")), ("@id", userId));
        Execute("UPDATE Dealers SET IsVerified=1,VerifiedOn=@d WHERE DealerId=@id", ("@d", DateTime.UtcNow.ToString("o")), ("@id", userId));
    }

    public void UpdatePassword(int userId, string newPassword)
    {
        var (hash, salt) = PasswordHasher.HashPassword(newPassword);
        InTransaction((c, tx) =>
        {
            Exec(c, tx, "UPDATE Users SET PasswordHash=@h,Salt=@s,UpdatedDate=@d WHERE UserId=@id",
                ("@h", hash), ("@s", salt), ("@d", DateTime.UtcNow.ToString("o")), ("@id", userId));
            Exec(c, tx, "DELETE FROM Sessions WHERE UserId=@id", ("@id", userId));
        });
    }

    public List<PaymentRow> ListPaymentsForBooking(int bookingId)
    {
        var list = new List<PaymentRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT PaymentId,BookingId,Amount,COALESCE(PaymentDate,''),Status,PaymentType,
            COALESCE(ReceiptNumber,''),COALESCE(PayOrderNumber,''),COALESCE(BankName,'')
            FROM Payments WHERE BookingId=@id ORDER BY PaymentId";
        Add(cmd, "@id", bookingId);
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new PaymentRow(I(r, 0), I(r, 1), (decimal)D(r, 2),
                S(r, 3), S(r, 4), S(r, 5), S(r, 6), S(r, 7), S(r, 8)));
        return list;
    }

    // ---------------- One-admin, lockout, sessions ----------------
    // True only when the single Admin has verified email (setup complete).
    public bool AdminSetupComplete()
        => ScalarLong("SELECT COUNT(*) FROM Users WHERE Role='Admin' AND IsEmailVerified=1") > 0;

    public bool AnyAdminRow()
        => ScalarLong("SELECT COUNT(*) FROM Users WHERE Role='Admin'") > 0;

    public DateTime? LastOtpCreatedUtc(int userId, string purpose)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT CreatedTime FROM OtpCodes WHERE UserId=@id AND Purpose=@p ORDER BY OtpId DESC LIMIT 1";
        Add(cmd, "@id", userId); Add(cmd, "@p", purpose);
        var v = cmd.ExecuteScalar() as string;
        return v == null ? null : ParseUtc(v);
    }

    public (int FailedCount, DateTime? LockedUntil) GetLockout(int userId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT FailedLoginCount,LockoutUntil FROM Users WHERE UserId=@id";
        Add(cmd, "@id", userId);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return (0, null);
        return (I(r, 0), r.IsDBNull(1) ? null : ParseUtc(S(r, 1)));
    }

    public void RecordFailedLogin(int userId)
    {
        // Atomic increment (H2). The account+IP lock in
        // RecordFailedLoginIp is the real gate (M4); this counter is
        // kept for Admin visibility.
        // LockoutUntil first: MySQL UPDATE assignments run
        // left-to-right, so the CASE must read the old counter.
        Execute(@"UPDATE Users SET
                LockoutUntil=CASE WHEN FailedLoginCount+1>=5 THEN @l ELSE LockoutUntil END,
                FailedLoginCount=FailedLoginCount+1
            WHERE UserId=@id",
            ("@l", DateTime.UtcNow.AddMinutes(15).ToString("o")), ("@id", userId));
    }

    public void ResetFailedLogins(int userId)
        => Execute("UPDATE Users SET FailedLoginCount=0,LockoutUntil=NULL WHERE UserId=@id", ("@id", userId));

    public void SaveSession(int userId, string tokenHash, DateTime expiryUtc)
        => Execute("INSERT INTO Sessions(UserId,TokenHash,ExpiryTime,CreatedDate) VALUES(@id,@h,@e,@c)",
            ("@id", userId), ("@h", tokenHash), ("@e", expiryUtc.ToString("o")),
            ("@c", DateTime.UtcNow.ToString("o")));

    public UserRow GetUserBySessionTokenHash(string tokenHash)
    {
        // One JOIN query (P-Med-2) + sliding renewal: a session lives
        // 24 hours, renews when under 12 hours remain, and can never
        // pass 7 days from creation (M9).
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT u.UserId,u.FullName,u.Email,u.PhoneNumber,u.PasswordHash,u.Salt,
                u.IsEmailVerified,u.Role,u.IsActive,COALESCE(NULLIF(u.Cnic,''),u.CnicMasked,''),u.IdentityStatus,
                COALESCE(u.ReferralCode,''),u.ReferredByUserId,s.ExpiryTime,COALESCE(s.CreatedDate,'')
            FROM Sessions s JOIN Users u ON u.UserId=s.UserId
            WHERE s.TokenHash=@h AND s.ExpiryTime>@now";
        Add(cmd, "@h", tokenHash); Add(cmd, "@now", DateTime.UtcNow.ToString("o"));
        UserRow user; DateTime expiry; string created;
        using (var r = cmd.ExecuteReader())
        {
            if (!r.Read()) return null;
            user = ReadUser(r);
            expiry = ParseUtc(S(r, 13)); created = S(r, 14);
        }
        DateTime absoluteCap = (created == "" ? DateTime.UtcNow : ParseUtc(created)).AddDays(7);
        if (expiry < DateTime.UtcNow.AddHours(12) && DateTime.UtcNow < absoluteCap)
        {
            DateTime renewed = DateTime.UtcNow.AddHours(24);
            if (renewed > absoluteCap) renewed = absoluteCap;
            Execute("UPDATE Sessions SET ExpiryTime=@e WHERE TokenHash=@h",
                ("@e", renewed.ToString("o")), ("@h", tokenHash));
        }
        return user;
    }

    public void DeleteSession(string tokenHash)
        => Execute("DELETE FROM Sessions WHERE TokenHash=@h", ("@h", tokenHash));

    public void UpdateCarPrice(int vehicleId, decimal price)
        => Execute("UPDATE Vehicles SET BasePrice=@p WHERE VehicleId=@id",
            ("@p", (long)Math.Round(price)), ("@id", vehicleId));

    // ---------------- Features: identity, dealer app, refunds, proofs,
    // tickets, audit, wishlist, delivery, inspection, referral ----------------
    public void Audit(int? actorUserId, string action, string details)
    {
        var (ipHash, userAgent) = AuditContext.Get();
        Execute(@"INSERT INTO AuditLog(ActorUserId,Action,Details,CreatedDate,IpHash,UserAgent)
            VALUES(@a,@act,@d,@date,@ip,@ua)",
            ("@a", actorUserId), ("@act", action),
            ("@d", InputGuard.Clean(details, 500)), ("@date", DateTime.UtcNow.ToString("o")),
            ("@ip", ipHash ?? ""), ("@ua", userAgent ?? ""));
    }

    public List<AuditRow> ListAudit(int limit = 100, int page = 1)
    {
        var list = new List<AuditRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT a.AuditId,COALESCE(u.FullName,'System'),a.Action,COALESCE(a.Details,''),a.CreatedDate
            FROM AuditLog a LEFT JOIN Users u ON u.UserId=a.ActorUserId ORDER BY a.AuditId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@lim", Math.Clamp(limit, 1, 100));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(limit, 1, 100));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new AuditRow(I(r, 0), S(r, 1), S(r, 2), S(r, 3), S(r, 4)));
        return list;
    }

    public void SubmitCnic(int userId, string cnicHash, string cnicMasked, string cnicFull = null)
        => Execute("UPDATE Users SET CnicHash=@h,CnicMasked=@m,Cnic=@f,IdentityStatus='Pending' WHERE UserId=@id",
            ("@h", cnicHash), ("@m", cnicMasked), ("@f", (object)cnicFull ?? DBNull.Value), ("@id", userId));

    public bool CnicHashUsedByOther(string cnicHash, int userId)
        => ScalarLong("SELECT COUNT(*) FROM Users WHERE CnicHash=@h AND UserId<>@id",
            ("@h", cnicHash), ("@id", userId)) > 0;

    public void SetIdentityStatus(int userId, string status)
        => Execute("UPDATE Users SET IdentityStatus=@s WHERE UserId=@id", ("@s", status), ("@id", userId));

    public UserRow GetUserByReferralCode(string code)
    {
        long id = ScalarLong("SELECT COALESCE((SELECT UserId FROM Users WHERE ReferralCode=@c),0)",
            ("@c", (code ?? "").Trim().ToUpperInvariant()));
        return id == 0 ? null : GetUserById((int)id);
    }

    public void SetReferredBy(int userId, int referrerId)
        => Execute("UPDATE Users SET ReferredByUserId=@r WHERE UserId=@id", ("@r", referrerId), ("@id", userId));

    public int ReferralCount(int userId)
        => (int)ScalarLong("SELECT COUNT(*) FROM Users WHERE ReferredByUserId=@id", ("@id", userId));

    // Quota check + insert in ONE transaction (user row FOR UPDATE),
    // so parallel requests cannot both pass the count check (H6 race).
    public int InsertDealerApplication(int userId, string shop, string address, string city, string phone, string docNote)
    {
        return InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT UserId FROM Users WHERE UserId=@u FOR UPDATE", ("@u", userId));
            if (Scalar(c, tx, "SELECT COUNT(*) FROM DealerApplications WHERE UserId=@u AND Status='Pending'",
                    ("@u", userId)) >= 1)
                throw new InvalidOperationException(
                    "You already have a dealer application waiting for Admin review.");
            if (Scalar(c, tx, "SELECT COUNT(*) FROM DealerApplications WHERE UserId=@u AND CreatedDate>@since",
                    ("@u", userId), ("@since", DateTime.UtcNow.AddDays(-1).ToString("o"))) >= 3)
                throw new InvalidOperationException("Dealer application limit reached for today.");
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO DealerApplications(UserId,ShopName,Address,City,Phone,DocumentNote,Status,CreatedDate)
                VALUES(@u,@s,@a,@city,@p,@doc,'Pending',@d);";
            Add(cmd, "@u", userId); Add(cmd, "@s", shop); Add(cmd, "@a", address); Add(cmd, "@city", city);
            Add(cmd, "@p", phone); Add(cmd, "@doc", docNote); Add(cmd, "@d", DateTime.UtcNow.ToString("o"));
            return InsertId(cmd);
        });
    }

    private const string DealerAppSelect = @"SELECT a.ApplicationId,a.UserId,u.FullName,u.Email,a.ShopName,
        COALESCE(a.Address,''),COALESCE(a.City,''),COALESCE(a.Phone,''),COALESCE(a.DocumentNote,''),
        a.Status,a.CreatedDate,COALESCE(a.ReviewNote,''),(SELECT COUNT(*) FROM DealerDocuments WHERE ApplicationId=a.ApplicationId OR UserId=a.UserId) FROM DealerApplications a JOIN Users u ON u.UserId=a.UserId";

    private static DealerApplicationRow ReadDealerApp(MySqlDataReader r) => new(
        I(r, 0), I(r, 1), S(r, 2), S(r, 3), S(r, 4), S(r, 5),
        S(r, 6), S(r, 7), S(r, 8), S(r, 9), S(r, 10), S(r, 11), I(r, 12));

    public List<DealerApplicationRow> ListDealerApplications(int? userId, int page = 1, int pageSize = 50)
    {
        var list = new List<DealerApplicationRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = DealerAppSelect + " WHERE (@u IS NULL OR a.UserId=@u) ORDER BY a.ApplicationId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@u", userId);
        Add(cmd, "@lim", Math.Clamp(pageSize, 1, 50));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadDealerApp(r));
        return list;
    }

    public DealerApplicationRow GetDealerApplication(int applicationId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = DealerAppSelect + " WHERE a.ApplicationId=@id";
        Add(cmd, "@id", applicationId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadDealerApp(r) : null;
    }

    public bool HasApprovedDealerApplication(int userId)
        => ScalarLong("SELECT COUNT(*) FROM DealerApplications WHERE UserId=@id AND Status='Approved'",
            ("@id", userId)) > 0;

    // Pending-only review (M2): a Rejected application can never be
    // re-approved; the dealer must submit a fresh application.
    // Approve: Pending only (a Rejected application can never flip back).
    // Reject: Pending, or Approved as a dealer revoke. Never Rejected again.
    public bool ReviewDealerApplication(int applicationId, string status, string note)
        => Execute(@"UPDATE DealerApplications SET Status=@s,ReviewNote=@n
            WHERE ApplicationId=@id AND (@s='Rejected' AND Status IN ('Pending','Approved')
                OR @s='Approved' AND Status='Pending')",
            ("@s", status), ("@n", InputGuard.Clean(note, 500)), ("@id", applicationId)) > 0;

    public int InsertRefundRequest(int bookingId, int userId, string reason)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"INSERT INTO RefundRequests(BookingId,UserId,Reason,Status,RequestedDate)
            VALUES(@b,@u,@r,'Requested',@d);";
        Add(cmd, "@b", bookingId); Add(cmd, "@u", userId); Add(cmd, "@r", reason ?? "");
        Add(cmd, "@d", DateTime.UtcNow.ToString("o"));
        return InsertId(cmd);
    }

    private const string RefundSelect = @"SELECT r.RefundId,r.BookingId,r.UserId,u.FullName,CONCAT(v.Make,' ',v.Model),
        COALESCE(r.Reason,''),r.Status,r.RequestedDate,COALESCE(r.ProcessedDate,''),COALESCE(r.AdminNote,''),
        COALESCE(t.Amount,0),COALESCE(r.BankName,''),COALESCE(r.AccountTitle,''),COALESCE(r.AccountNumber,'') FROM RefundRequests r JOIN Users u ON u.UserId=r.UserId
        JOIN Bookings b ON b.BookingId=r.BookingId JOIN GroupDeals d ON d.DealId=b.DealId
        JOIN Vehicles v ON v.VehicleId=d.VehicleId LEFT JOIN Tokens t ON t.BookingId=r.BookingId";

    private static RefundRow ReadRefund(MySqlDataReader r)
    {
        string acct = HashPepper.DecryptField(S(r, 13));
        string masked = acct.Length <= 4 ? acct : "****" + acct.Substring(acct.Length - 4);
        return new(I(r, 0), I(r, 1), I(r, 2), S(r, 3), S(r, 4),
            S(r, 5), S(r, 6), S(r, 7), S(r, 8), S(r, 9),
            (decimal)D(r, 10), S(r, 11), S(r, 12), masked);
    }

    public List<RefundRow> ListRefunds(int? userId, int page = 1, int pageSize = 50)
    {
        var list = new List<RefundRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = RefundSelect + " WHERE (@u IS NULL OR r.UserId=@u) ORDER BY r.RefundId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@u", userId);
        Add(cmd, "@lim", Math.Clamp(pageSize, 1, 50));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadRefund(r));
        return list;
    }

    public RefundRow GetRefund(int refundId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = RefundSelect + " WHERE r.RefundId=@id";
        Add(cmd, "@id", refundId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadRefund(r) : null;
    }

    public void SetRefundStatus(int refundId, string status, string note)
        => Execute("UPDATE RefundRequests SET Status=@s,AdminNote=@n,ProcessedDate=@d WHERE RefundId=@id",
            ("@s", status), ("@n", note ?? ""), ("@d", DateTime.UtcNow.ToString("o")), ("@id", refundId));

    public void SetTokenStatusForBooking(int bookingId, string status)
        => Execute("UPDATE Tokens SET Status=@s,RefundDate=CASE WHEN @s='Refunded' THEN @d ELSE RefundDate END WHERE BookingId=@id",
            ("@s", status), ("@d", DateTime.UtcNow.ToString("o")), ("@id", bookingId));

    public int InsertPaymentProof(int bookingId, int userId, string fileName, string contentType,
        int sizeBytes, string storedPath, string purpose = "Token", int? paymentId = null,
        string fileHash = null, long expectedAmount = 0)
    {
        return InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT BookingId FROM Bookings WHERE BookingId=@id FOR UPDATE",
                ("@id", bookingId));
            if (Scalar(c, tx, "SELECT COUNT(*) FROM PaymentProofs WHERE BookingId=@b AND Status='Pending'",
                    ("@b", bookingId)) >= 5 ||
                Scalar(c, tx, "SELECT COUNT(*) FROM PaymentProofs WHERE BookingId=@b",
                    ("@b", bookingId)) >= 20)
                throw new InvalidOperationException(
                    "Proof limit reached for this booking (5 pending / 20 total).");
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO PaymentProofs(BookingId,UserId,FileName,ContentType,SizeBytes,StoredPath,Status,UploadedDate,Purpose,PaymentId,FileHash,ExpectedAmount)
                VALUES(@b,@u,@f,@ct,@size,@path,'Pending',@d,@p,@pay,@hash,@expected);";
            Add(cmd, "@b", bookingId); Add(cmd, "@u", userId);
            Add(cmd, "@f", InputGuard.Clean(fileName, 120));
            Add(cmd, "@ct", contentType); Add(cmd, "@size", sizeBytes); Add(cmd, "@path", storedPath);
            Add(cmd, "@d", DateTime.UtcNow.ToString("o"));
            Add(cmd, "@p", purpose); Add(cmd, "@pay", paymentId);
            Add(cmd, "@hash", fileHash ?? ""); Add(cmd, "@expected", expectedAmount);
            return InsertId(cmd);
        });
    }

    private const string ProofSelect = @"SELECT p.ProofId,p.BookingId,p.UserId,u.FullName,p.FileName,p.ContentType,
        p.SizeBytes,p.Status,p.UploadedDate,COALESCE(p.AdminNote,''),COALESCE(p.Purpose,'Token'),p.PaymentId,p.StoredPath,
        COALESCE(p.FileHash,''),COALESCE(p.ExpectedAmount,0),
        (SELECT COUNT(*) FROM PaymentProofs d WHERE d.FileHash=p.FileHash AND d.FileHash<>''
            AND d.ProofId<>p.ProofId) FROM PaymentProofs p
        JOIN Users u ON u.UserId=p.UserId";

    private static PaymentProofRow ReadProof(MySqlDataReader r) => new(
        I(r, 0), I(r, 1), I(r, 2), S(r, 3), S(r, 4), S(r, 5),
        I(r, 6), S(r, 7), S(r, 8), S(r, 9), S(r, 10),
        r.IsDBNull(11) ? null : I(r, 11), S(r, 12),
        S(r, 13), L(r, 14), I(r, 15));

    public List<PaymentProofRow> ListPaymentProofs(int? userId, int page = 1, int pageSize = 50)
    {
        var list = new List<PaymentProofRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = ProofSelect + " WHERE (@u IS NULL OR p.UserId=@u) ORDER BY p.ProofId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@u", userId);
        Add(cmd, "@lim", Math.Clamp(pageSize, 1, 50));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadProof(r));
        return list;
    }

    public PaymentProofRow GetPaymentProof(int proofId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = ProofSelect + " WHERE p.ProofId=@id";
        Add(cmd, "@id", proofId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? ReadProof(r) : null;
    }

    public void SetPaymentProofStatus(int proofId, string status, string note)
        => Execute("UPDATE PaymentProofs SET Status=@s,AdminNote=@n WHERE ProofId=@id",
            ("@s", status), ("@n", note ?? ""), ("@id", proofId));

    public int InsertTicket(int userId, string subject, string message, string category = "General")
    {
        return InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT UserId FROM Users WHERE UserId=@u FOR UPDATE", ("@u", userId));
            if (Scalar(c, tx, "SELECT COUNT(*) FROM SupportTickets WHERE UserId=@u AND CreatedDate>@since",
                    ("@u", userId), ("@since", DateTime.UtcNow.AddDays(-1).ToString("o"))) >= 10)
                throw new InvalidOperationException("Support ticket limit reached for today (10).");
            using var cmd = c.CreateCommand(); cmd.Transaction = tx;
            cmd.CommandText = @"INSERT INTO SupportTickets(UserId,Subject,Message,Status,CreatedDate,Category)
                VALUES(@u,@s,@m,'Open',@d,@cat);";
            Add(cmd, "@u", userId); Add(cmd, "@s", InputGuard.Clean(subject, 120));
            Add(cmd, "@m", InputGuard.Clean(message, 2000));
            Add(cmd, "@d", DateTime.UtcNow.ToString("o")); Add(cmd, "@cat", category ?? "General");
            return InsertId(cmd);
        });
    }

    public List<TicketRow> ListTickets(int? userId, int page = 1, int pageSize = 50)
    {
        var list = new List<TicketRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT t.TicketId,t.UserId,u.FullName,t.Subject,t.Message,t.Status,t.CreatedDate,COALESCE(t.Category,'General')
            FROM SupportTickets t JOIN Users u ON u.UserId=t.UserId
            WHERE (@u IS NULL OR t.UserId=@u) ORDER BY t.TicketId DESC LIMIT @lim OFFSET @off";
        Add(cmd, "@u", userId);
        Add(cmd, "@lim", Math.Clamp(pageSize, 1, 50));
        Add(cmd, "@off", (Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 50));
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new TicketRow(I(r, 0), I(r, 1), S(r, 2),
            S(r, 3), S(r, 4), S(r, 5), S(r, 6), S(r, 7)));
        return list;
    }

    public TicketRow GetTicket(int ticketId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT t.TicketId,t.UserId,u.FullName,t.Subject,t.Message,t.Status,t.CreatedDate,COALESCE(t.Category,'General')
            FROM SupportTickets t JOIN Users u ON u.UserId=t.UserId WHERE t.TicketId=@id";
        Add(cmd, "@id", ticketId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? new TicketRow(I(r, 0), I(r, 1), S(r, 2),
            S(r, 3), S(r, 4), S(r, 5), S(r, 6), S(r, 7)) : null;
    }

    // All replies for a page of tickets in ONE query (was N+1, P-High-1).
    public Dictionary<int, List<TicketReplyRow>> ListRepliesForTickets(List<int> ticketIds)
    {
        var map = ticketIds.ToDictionary(id => id, _ => new List<TicketReplyRow>());
        if (ticketIds.Count == 0) return map;
        using var c = Open(); using var cmd = c.CreateCommand();
        var names = ticketIds.Select((_, i) => "@t" + i).ToList();
        cmd.CommandText = @"SELECT r.ReplyId,r.TicketId,u.FullName,u.Role,r.Message,r.CreatedDate
            FROM TicketReplies r JOIN Users u ON u.UserId=r.UserId
            WHERE r.TicketId IN (" + string.Join(",", names) + ") ORDER BY r.ReplyId";
        for (int i = 0; i < ticketIds.Count; i++) Add(cmd, names[i], ticketIds[i]);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var row = new TicketReplyRow(I(r, 0), I(r, 1), S(r, 2),
                S(r, 3), S(r, 4), S(r, 5));
            if (map.TryGetValue(row.TicketId, out var list)) list.Add(row);
        }
        return map;
    }

    public void SetTicketStatus(int ticketId, string status)
        => Execute("UPDATE SupportTickets SET Status=@s WHERE TicketId=@id", ("@s", status), ("@id", ticketId));

    public void InsertTicketReply(int ticketId, int userId, string message)
    {
        InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT UserId FROM Users WHERE UserId=@u FOR UPDATE", ("@u", userId));
            if (Scalar(c, tx, "SELECT COUNT(*) FROM TicketReplies WHERE UserId=@u AND CreatedDate>@since",
                    ("@u", userId), ("@since", DateTime.UtcNow.AddDays(-1).ToString("o"))) >= 50)
                throw new InvalidOperationException("Ticket reply limit reached for today (50).");
            Exec(c, tx, "INSERT INTO TicketReplies(TicketId,UserId,Message,CreatedDate) VALUES(@t,@u,@m,@d)",
                ("@t", ticketId), ("@u", userId), ("@m", message),
                ("@d", DateTime.UtcNow.ToString("o")));
        });
    }

    public List<TicketReplyRow> ListTicketReplies(int ticketId)
    {
        var list = new List<TicketReplyRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT r.ReplyId,r.TicketId,u.FullName,u.Role,r.Message,r.CreatedDate
            FROM TicketReplies r JOIN Users u ON u.UserId=r.UserId WHERE r.TicketId=@t ORDER BY r.ReplyId";
        Add(cmd, "@t", ticketId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new TicketReplyRow(I(r, 0), I(r, 1), S(r, 2),
            S(r, 3), S(r, 4), S(r, 5)));
        return list;
    }

    public void AddWishlist(int userId, int dealId)
    {
        InTransaction((c, tx) =>
        {
            LockRow(c, tx, "SELECT UserId FROM Users WHERE UserId=@u FOR UPDATE", ("@u", userId));
            bool exists = Scalar(c, tx,
                "SELECT COUNT(*) FROM Wishlist WHERE UserId=@u AND DealId=@d",
                ("@u", userId), ("@d", dealId)) > 0;
            if (!exists && Scalar(c, tx,
                    "SELECT COUNT(*) FROM Wishlist WHERE UserId=@u", ("@u", userId)) >= 200)
                throw new InvalidOperationException("Wishlist limit reached (200 deals).");
            Exec(c, tx, "INSERT IGNORE INTO Wishlist(UserId,DealId,CreatedDate) VALUES(@u,@d,@date)",
                ("@u", userId), ("@d", dealId), ("@date", DateTime.UtcNow.ToString("o")));
        });
    }

    public void RemoveWishlist(int userId, int dealId)
        => Execute("DELETE FROM Wishlist WHERE UserId=@u AND DealId=@d", ("@u", userId), ("@d", dealId));

    public List<DealRow> ListWishlistDeals(int userId)
    {
        var list = new List<DealRow>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = DealSelect + " JOIN Wishlist w ON w.DealId=d.DealId WHERE w.UserId=@u ORDER BY w.CreatedDate DESC LIMIT 50";
        Add(cmd, "@u", userId); Add(cmd, "@wishUser", userId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(ReadDeal(r));
        return list;
    }

    public List<int> WishlistUserIdsForDeal(int dealId)
    {
        var list = new List<int>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT UserId FROM Wishlist WHERE DealId=@d LIMIT 500";
        Add(cmd, "@d", dealId);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(I(r, 0));
        return list;
    }

    public bool NotificationSentToday(int userId, string message)
        => ScalarLong("SELECT COUNT(*) FROM Notifications WHERE UserId=@u AND Message=@m AND LEFT(SentDate,10)=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d')",
            ("@u", userId), ("@m", message)) > 0;

    public void SetDeliveryStage(int bookingId, string stage)
        => Execute("UPDATE Bookings SET DeliveryStage=@s WHERE BookingId=@id", ("@s", stage), ("@id", bookingId));

    public void InsertInspection(int vehicleId, string inspector, int passed, int total,
        string result, string notes, string checklist = "")
        => Execute(@"INSERT INTO Inspections(UsedCarId,InspectorName,InspectionDate,CheckpointsPassed,TotalCheckpoints,Result,ReportNotes,Checklist)
            VALUES(@id,@name,@d,@p,@t,@r,@n,@chk)",
            ("@id", vehicleId), ("@name", inspector), ("@d", DateTime.UtcNow.ToString("o")),
            ("@p", passed), ("@t", total), ("@r", result), ("@n", notes), ("@chk", checklist ?? ""));

    public InspectionRow GetLatestInspection(int vehicleId)
    {
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT InspectionId,UsedCarId,COALESCE(InspectorName,''),COALESCE(InspectionDate,''),
            COALESCE(CheckpointsPassed,0),COALESCE(TotalCheckpoints,0),COALESCE(Result,''),COALESCE(ReportNotes,''),COALESCE(Checklist,'')
            FROM Inspections WHERE UsedCarId=@id ORDER BY InspectionId DESC LIMIT 1";
        Add(cmd, "@id", vehicleId);
        using var r = cmd.ExecuteReader();
        return r.Read() ? new InspectionRow(I(r, 0), I(r, 1), S(r, 2), S(r, 3),
            I(r, 4), I(r, 5), S(r, 6), S(r, 7), S(r, 8)) : null;
    }

    // ---------------- Account deletion (Google Play requirement) ----------------
    // Returns a clear blocker message, or null when deletion may proceed.
    // Money must never vanish: active booking, held token, pending refund
    // or pending dealer quote blocks deletion until it is resolved.
    public string AccountDeletionBlocker(int userId)
    {
        if (ScalarLong(@"SELECT COUNT(*) FROM Bookings b JOIN Tokens t ON t.BookingId=b.BookingId
                WHERE b.BuyerId=@id AND b.Status<>'Cancelled' AND t.Status IN ('TokenPending','Held','RefundRequested','RefundApproved')",
                ("@id", userId)) > 0)
            return "You have an active booking. Cancel it first. If token money is held, wait for the refund to be Paid, then delete your account.";
        if (ScalarLong("SELECT COUNT(*) FROM RefundRequests WHERE UserId=@id AND Status IN ('Requested','Approved')",
                ("@id", userId)) > 0)
            return "You have a refund in progress. Wait until it is Paid or Rejected, then delete your account.";
        if (ScalarLong("SELECT COUNT(*) FROM Quotes WHERE DealerId=@id AND Status IN ('Pending','Accepted')",
                ("@id", userId)) > 0)
            return "You have a pending or accepted dealer quote. Ask Admin to close that deal first, then delete your account.";
        return null;
    }

    // Delete personal data, keep only anonymised financial records.
    // Sessions, OTPs, wishlist, notifications, dealer applications and
    // payment-proof rows are deleted. The user row is anonymised so old
    // bookings, payments, receipts, quotes and audit entries still join
    // without naming the person. Caller deletes proof files from disk.
    public List<string> DeleteAccountData(int userId)
    {
        var proofPaths = new List<string>();
        using (var c = Open())
        {
            using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT StoredPath FROM PaymentProofs WHERE UserId=@id UNION SELECT StoredPath FROM DealerDocuments WHERE UserId=@id";
            Add(cmd, "@id", userId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) proofPaths.Add(S(r, 0));
        }
        Execute("DELETE FROM Sessions WHERE UserId=@id", ("@id", userId));
        Execute("DELETE FROM OtpCodes WHERE UserId=@id", ("@id", userId));
        Execute("DELETE FROM Wishlist WHERE UserId=@id", ("@id", userId));
        Execute("DELETE FROM Notifications WHERE UserId=@id", ("@id", userId));
        Execute("DELETE FROM DealerApplications WHERE UserId=@id", ("@id", userId));
        Execute("DELETE FROM PaymentProofs WHERE UserId=@id", ("@id", userId));
        Execute("DELETE FROM DealerDocuments WHERE UserId=@id", ("@id", userId));
        Execute("DELETE FROM SavedSearches WHERE UserId=@id", ("@id", userId));
        Execute("DELETE FROM FavouriteCars WHERE UserId=@id", ("@id", userId));
        // M7: refund bank details and payment bank fields are personal
        // data - scrub them, keep only amount/status financial records.
        Execute("UPDATE RefundRequests SET BankName='',AccountTitle='',AccountNumber='',Reason='Removed when the account was deleted.' WHERE UserId=@id", ("@id", userId));
        Execute(@"UPDATE Payments SET BankName='',Branch='',PayableTo='',PayOrderNumber=''
            WHERE BookingId IN (SELECT BookingId FROM Bookings WHERE BuyerId=@id)", ("@id", userId));
        Execute("UPDATE CancellationRequests SET BankName='',AccountTitle='',AccountNumber='',Reason='' WHERE UserId=@id", ("@id", userId));
        Execute("DELETE FROM LoginFailures WHERE UserId=@id", ("@id", userId));
        Execute("DELETE FROM AuthAttempts WHERE UserId=@id", ("@id", userId));
        // Dealer cars of a deleted account: hide + reject, delete pictures.
        using (var c2 = Open())
        {
            using var q = c2.CreateCommand();
            q.CommandText = @"SELECT StoredPath FROM CarImages WHERE VehicleId IN
                (SELECT VehicleId FROM Vehicles WHERE OwnerUserId=@id)";
            Add(q, "@id", userId);
            using var r2 = q.ExecuteReader();
            while (r2.Read()) proofPaths.Add(S(r2, 0));
        }
        Execute(@"DELETE FROM CarImages WHERE VehicleId IN
            (SELECT VehicleId FROM Vehicles WHERE OwnerUserId=@id)", ("@id", userId));
        Execute("UPDATE Vehicles SET ApprovalStatus='Rejected',IsAvailable=0,OwnerUserId=NULL WHERE OwnerUserId=@id", ("@id", userId));
        Execute("UPDATE Quotes SET Notes='' WHERE DealerId=@id", ("@id", userId));
        Execute("UPDATE SupportTickets SET Subject='Deleted account ticket',Message='Removed when the account was deleted.' WHERE UserId=@id", ("@id", userId));
        Execute("UPDATE TicketReplies SET Message='Removed when the account was deleted.' WHERE UserId=@id", ("@id", userId));
        Execute("UPDATE Users SET ReferredByUserId=NULL WHERE ReferredByUserId=@id", ("@id", userId));
        var (hash, salt) = PasswordHasher.HashPassword(Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"));
        Execute(@"UPDATE Users SET FullName='Deleted User', Email=@e, PhoneNumber='',
                PasswordHash=@h, Salt=@s, IsEmailVerified=0, IsActive=0,
                Cnic=NULL, CnicHash=NULL, CnicMasked=NULL, IdentityStatus='NotSubmitted',
                ReferralCode=NULL, ReferredByUserId=NULL, FailedLoginCount=0, LockoutUntil=NULL
                WHERE UserId=@id",
            ("@e", "deleted-" + userId + "@deleted.invalid"), ("@h", hash), ("@s", salt), ("@id", userId));
        Execute("DELETE FROM Buyers WHERE BuyerId=@id", ("@id", userId));
        Execute("UPDATE Dealers SET DealershipName='Deleted Dealer',ShowroomAddress='',City='',Ntn=NULL,IsVerified=0 WHERE DealerId=@id", ("@id", userId));
        Audit(null, "AccountDeleted", "User #" + userId + " deleted their account. Personal data removed; financial records anonymised.");
        return proofPaths;
    }
}
