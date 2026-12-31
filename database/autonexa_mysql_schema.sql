-- =====================================================================
-- AutoNexa - Group Car Buying System
-- MySQL 8.0 schema (tested target: MySQL Server 8.0.46, InnoDB, utf8mb4)
-- Backend: C# / .NET (ASP.NET Core) + MySqlConnector.
--
-- HOW TO RUN (Rafay laptop): MySQL Workbench -> connect as root ->
--   File > Open SQL Script > this file > Execute (lightning button).
--   Or PowerShell with the FULL mysql.exe path (not in PATH):
--   & "C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe" -u root -p < database\autonexa_mysql_schema.sql
--   (-p makes MySQL ask for the root password on the laptop only.
--    Never send the root password in chat/WhatsApp/screenshot.)
-- Safe to run again: CREATE TABLE IF NOT EXISTS + seed only when empty.
-- It never drops or deletes existing AutoNexa data.
--
-- TABLE MAP
--   Proposal tables (16): Users, Buyers, Dealers, Admins, Vehicles,
--     NewCars, UsedCars, GroupDeals, Bookings, Tokens, Payments, Quotes,
--     Negotiations, Notifications, Inspections, Receipts.
--   Extra app tables (16, security/features): OtpCodes, Sessions,
--     DealerApplications, RefundRequests, PaymentProofs, SupportTickets,
--     TicketReplies, AuditLog, Wishlist, CarImages, DealerDocuments,
--     SavedSearches, FavouriteCars, AuthAttempts, LoginFailures,
--     CancellationRequests. (16 + 16 = 32 tables; count them in
--     SHOW TABLES for the database teacher.)
--
-- DESIGN NOTES (viva answers)
--   * Money = BIGINT whole Pakistani rupees (no paisa, no float error).
--     Percent = DOUBLE. Boolean = TINYINT 0/1.
--   * Date/time columns are VARCHAR(40) holding UTC ISO-8601 text
--     written by C# DateTime.UtcNow.ToString("o"), e.g.
--     2026-12-24T03:32:04.1234567Z. Same format everywhere, so text
--     comparison = time comparison and the phone shows the same value
--     the database teacher sees. Deadline/valid-until dates are
--     yyyy-MM-dd text. This is deliberate and documented, not a mistake.
--   * "One admin only", "one active booking per buyer+deal", "one open
--     refund", "one pending quote" etc. were partial unique indexes in
--     the old embedded database. MySQL has no partial indexes, so each
--     uses a GENERATED guard column that is 1 only for the guarded
--     state and NULL otherwise, plus a UNIQUE key on the guard.
--     NULLs never clash in a MySQL unique key, so history rows are free.
--   * Foreign keys: money/history rows are protected (RESTRICT / SET
--     NULL); private child rows (sessions, OTPs, wishlist) CASCADE.
--   * No user/Admin is seeded here. The single Admin is created only
--     from the backend terminal (create-admin), never in the app/SQL.
--   * Seed cars at the end are SAMPLE catalogue prices, clearly marked
--     "Admin must verify" in PriceSource. No fake users/deals/bookings.
-- =====================================================================

CREATE DATABASE IF NOT EXISTS autonexa
  CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE autonexa;

-- ---------------------------------------------------------------------
-- App database user (run once as root, AFTER choosing a password).
-- The backend must NOT run as root in normal use. Replace the
-- placeholder password below in Workbench, execute only these 3 lines,
-- then delete the password from the editor tab. Never commit it.
-- The same password is typed on the laptop only, into the
-- AUTONEXA_MYSQL_CONNECTION environment variable (Read-Host prompt).
--
-- CREATE USER IF NOT EXISTS 'autonexa_app'@'localhost'
--   IDENTIFIED WITH caching_sha2_password BY 'REPLACE-WITH-YOUR-OWN-STRONG-PASSWORD';
-- GRANT ALL PRIVILEGES ON autonexa.* TO 'autonexa_app'@'localhost';
-- FLUSH PRIVILEGES;
-- (ALL on autonexa.* only: the backend creates tables IF NOT EXISTS on
--  first start. It gets no rights on mysql/sakila/world or other DBs.
--  MySQL stays on localhost:3306; only the C# backend connects to it.
--  The phone never connects to MySQL and 3306 is never opened on Wi-Fi.)
-- ---------------------------------------------------------------------

-- =====================================================================
-- PART 1: PROPOSAL TABLES (16)
-- =====================================================================

-- 1. Users: every login account (Buyer / Dealer / the one Admin).
CREATE TABLE IF NOT EXISTS Users (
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
  COMMENT = 'Proposal 1/16: login accounts';

-- 2. Buyers: buyer profile, 1-to-1 with Users.
CREATE TABLE IF NOT EXISTS Buyers (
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
  COMMENT = 'Proposal 2/16: buyer profiles';

-- 3. Dealers: dealer profile, 1-to-1 with Users.
CREATE TABLE IF NOT EXISTS Dealers (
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
  COMMENT = 'Proposal 3/16: dealer profiles';

-- 4. Admins: admin profile, 1-to-1 with Users (exactly one row ever).
CREATE TABLE IF NOT EXISTS Admins (
  AdminId INT NOT NULL,
  AdminLevel VARCHAR(40) NULL,
  LastLogin VARCHAR(40) NULL,
  PRIMARY KEY (AdminId),
  CONSTRAINT FK_Admins_User FOREIGN KEY (AdminId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Proposal 4/16: the single Admin profile';

-- 5. Vehicles: car catalogue (New and Used). App screen name: Cars.
CREATE TABLE IF NOT EXISTS Vehicles (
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
  COMMENT = 'Proposal 5/16: car catalogue (Cars screen)';

-- 6. NewCars: new-car details, 1-to-1 with Vehicles.
CREATE TABLE IF NOT EXISTS NewCars (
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
  COMMENT = 'Proposal 6/16: new-car details';

-- 7. UsedCars: used-car details, 1-to-1 with Vehicles.
--    `Condition` is a MySQL reserved word, so it is always backticked.
CREATE TABLE IF NOT EXISTS UsedCars (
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
  COMMENT = 'Proposal 7/16: used-car details';

-- 8. GroupDeals: one group-buying deal for one car. App name: Deals.
--    Snapshot price/name freeze at creation so later car edits can
--    never reprice a live deal.
CREATE TABLE IF NOT EXISTS GroupDeals (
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
  COMMENT = 'Proposal 8/16: group deals (Deals screen)';

-- 9. Bookings: one buyer seat in one deal.
CREATE TABLE IF NOT EXISTS Bookings (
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
  COMMENT = 'Proposal 9/16: buyer seats in deals';

-- 10. Tokens: refundable seat token, 1-to-1 with Bookings.
CREATE TABLE IF NOT EXISTS Tokens (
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
  COMMENT = 'Proposal 10/16: refundable tokens';

-- 11. Payments: token and pay-order payment records.
CREATE TABLE IF NOT EXISTS Payments (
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
  COMMENT = 'Proposal 11/16: payments';

-- 12. Quotes: dealer price quotes for a deal.
CREATE TABLE IF NOT EXISTS Quotes (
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
  COMMENT = 'Proposal 12/16: dealer quotes';

-- 13. Negotiations: negotiation state, 1-to-1 with GroupDeals.
CREATE TABLE IF NOT EXISTS Negotiations (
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
  COMMENT = 'Proposal 13/16: negotiations';

-- 14. Notifications: in-app notifications.
CREATE TABLE IF NOT EXISTS Notifications (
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
  COMMENT = 'Proposal 14/16: notifications';

-- 15. Inspections: used-car inspection reports.
CREATE TABLE IF NOT EXISTS Inspections (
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
  COMMENT = 'Proposal 15/16: inspections';

-- 16. Receipts: issued only after Admin verifies payment proof.
CREATE TABLE IF NOT EXISTS Receipts (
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
  COMMENT = 'Proposal 16/16: receipts';

-- =====================================================================
-- PART 2: EXTRA APP TABLES (16) - security and v4 features.
-- These are NOT proposal tables; say so plainly if a teacher asks.
-- =====================================================================

-- E1. OtpCodes: email OTP hashes (code itself is never stored/shown).
CREATE TABLE IF NOT EXISTS OtpCodes (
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
  COMMENT = 'Extra: email OTP hashes';

-- E2. Sessions: login session token hashes (raw token only on phone).
CREATE TABLE IF NOT EXISTS Sessions (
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
  COMMENT = 'Extra: login sessions';

-- E3. DealerApplications: buyer asks to become a verified dealer.
CREATE TABLE IF NOT EXISTS DealerApplications (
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
  COMMENT = 'Extra: dealer applications';

-- E4. RefundRequests: Requested -> Approved -> Paid (or Rejected).
--     AccountNumber is AES-GCM encrypted text (enc:v1:...), not plain.
CREATE TABLE IF NOT EXISTS RefundRequests (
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
  COMMENT = 'Extra: refund requests';

-- E5. PaymentProofs: uploaded bank proof files (file on disk, row here).
CREATE TABLE IF NOT EXISTS PaymentProofs (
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
  COMMENT = 'Extra: payment proof uploads';

-- E6. SupportTickets + E7. TicketReplies.
CREATE TABLE IF NOT EXISTS SupportTickets (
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
  COMMENT = 'Extra: support tickets';

CREATE TABLE IF NOT EXISTS TicketReplies (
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
  COMMENT = 'Extra: support ticket replies';

-- E8. AuditLog: who did what (money/admin actions). IP is hashed.
CREATE TABLE IF NOT EXISTS AuditLog (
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
  COMMENT = 'Extra: audit log';

-- E9. Wishlist: saved deals.
CREATE TABLE IF NOT EXISTS Wishlist (
  UserId INT NOT NULL,
  DealId INT NOT NULL,
  CreatedDate VARCHAR(40) NOT NULL,
  PRIMARY KEY (UserId, DealId),
  CONSTRAINT FK_Wishlist_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE,
  CONSTRAINT FK_Wishlist_Deal FOREIGN KEY (DealId)
    REFERENCES GroupDeals (DealId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: wishlist deals';

-- E10. CarImages: car pictures (file on disk, row here, max 10/car).
CREATE TABLE IF NOT EXISTS CarImages (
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
  COMMENT = 'Extra: car pictures';

-- E11. DealerDocuments: dealer verification document uploads.
CREATE TABLE IF NOT EXISTS DealerDocuments (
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
  COMMENT = 'Extra: dealer documents';

-- E12. SavedSearches + E13. FavouriteCars.
CREATE TABLE IF NOT EXISTS SavedSearches (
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
  COMMENT = 'Extra: saved searches';

CREATE TABLE IF NOT EXISTS FavouriteCars (
  UserId INT NOT NULL,
  VehicleId INT NOT NULL,
  CreatedDate VARCHAR(40) NOT NULL,
  PRIMARY KEY (UserId, VehicleId),
  CONSTRAINT FK_FavouriteCars_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE,
  CONSTRAINT FK_FavouriteCars_Vehicle FOREIGN KEY (VehicleId)
    REFERENCES Vehicles (VehicleId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: favourite cars';

-- E14. AuthAttempts: OTP step bound to a password-verified attempt.
CREATE TABLE IF NOT EXISTS AuthAttempts (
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
  COMMENT = 'Extra: OTP auth attempts';

-- E15. LoginFailures: account+IP lockout (5 fails = 15 minute lock).
CREATE TABLE IF NOT EXISTS LoginFailures (
  UserId INT NOT NULL,
  IpHash VARCHAR(128) NOT NULL COMMENT 'Hashed IP, never plain IP',
  FailCount INT NOT NULL DEFAULT 0,
  LockedUntil VARCHAR(40) NULL,
  LastFailure VARCHAR(40) NULL,
  PRIMARY KEY (UserId, IpHash),
  CONSTRAINT FK_LoginFailures_User FOREIGN KEY (UserId)
    REFERENCES Users (UserId) ON DELETE CASCADE
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci
  COMMENT = 'Extra: login lockout';

-- E16. CancellationRequests: buyer cancel after price lock needs Admin.
-- (Count check: 16 proposal + OtpCodes, Sessions, DealerApplications,
--  RefundRequests, PaymentProofs, SupportTickets, TicketReplies,
--  AuditLog, Wishlist, CarImages, DealerDocuments, SavedSearches,
--  FavouriteCars, AuthAttempts, LoginFailures, CancellationRequests
--  = 16 extra, 32 tables total. SHOW TABLES is the truth; count there.)
CREATE TABLE IF NOT EXISTS CancellationRequests (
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
  COMMENT = 'Extra: cancellation requests';

-- =====================================================================
-- PART 3: SEED - starter car catalogue ONLY (same 9 cars the backend
-- seeds on first start when Vehicles is empty). Sample prices: Admin
-- must verify before a real deal. No users, deals or bookings seeded.
-- =====================================================================
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
    VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
    ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT Make, Model, Yr, Price, '', 1, 'Used', 'Petrol', 5, '',
  'TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price', '',
  'Good-condition used car sample. Inspection is important before buying.',
  'TEST sample only. Buyer must inspect the car and documents before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(), '%Y-%m-%dT%H:%i:%s.0000000Z'), NULL, 'Approved'
FROM (
  SELECT 'Suzuki' AS Make, 'Alto' AS Model, 2021 AS Yr, 2400000 AS Price, 58000 AS Km
  UNION ALL SELECT 'Suzuki', 'Cultus', 2021, 2950000, 62000
  UNION ALL SELECT 'Suzuki', 'Wagon R', 2020, 2400000, 71000
  UNION ALL SELECT 'Honda', 'City', 2021, 3950000, 54000
  UNION ALL SELECT 'Toyota', 'Yaris', 2021, 3950000, 49000
  UNION ALL SELECT 'Toyota', 'Corolla', 2020, 4800000, 68000
  UNION ALL SELECT 'Honda', 'Civic', 2020, 5350000, 61000
  UNION ALL SELECT 'Kia', 'Sportage', 2020, 5350000, 72000
  UNION ALL SELECT 'Hyundai', 'Tucson', 2021, 5550000, 55000
) AS seed
WHERE NOT EXISTS (SELECT 1 FROM Vehicles);

INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus,
    RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, s.Km, 'Good (TEST sample)', 'Inspection needed', NULL, NULL, 1
FROM Vehicles v
JOIN (
  SELECT 'Suzuki' AS Make, 'Alto' AS Model, 58000 AS Km
  UNION ALL SELECT 'Suzuki', 'Cultus', 62000
  UNION ALL SELECT 'Suzuki', 'Wagon R', 71000
  UNION ALL SELECT 'Honda', 'City', 54000
  UNION ALL SELECT 'Toyota', 'Yaris', 49000
  UNION ALL SELECT 'Toyota', 'Corolla', 68000
  UNION ALL SELECT 'Honda', 'Civic', 61000
  UNION ALL SELECT 'Kia', 'Sportage', 72000
  UNION ALL SELECT 'Hyundai', 'Tucson', 55000
) AS s ON s.Make = v.Make AND s.Model = v.Model
WHERE v.VehicleType = 'Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId = v.VehicleId);

-- Basic specs for seed used cars (variant/transmission/engine cc live in
-- the NewCars spec table; cards/detail read cc from there).
INSERT INTO NewCars (VehicleId, Variant, Transmission, EngineCapacityCc,
    GroupDiscountPercent, EstimatedDeliveryDays)
SELECT v.VehicleId, s.Variant, 'Automatic', s.Cc, s.Disc, 14
FROM Vehicles v
JOIN (
  SELECT 'Suzuki' AS Make, 'Alto' AS Model, 'VXR AGS' AS Variant, 660 AS Cc, 3.0 AS Disc
  UNION ALL SELECT 'Suzuki', 'Cultus', 'VXL AGS', 998, 2.5
  UNION ALL SELECT 'Suzuki', 'Wagon R', 'VXL AGS', 998, 2.5
  UNION ALL SELECT 'Honda', 'City', '1.2 CVT', 1199, 2.0
  UNION ALL SELECT 'Toyota', 'Yaris', 'ATIV CVT 1.3', 1329, 2.0
  UNION ALL SELECT 'Toyota', 'Corolla', 'Altis 1.6 CVT', 1598, 2.5
  UNION ALL SELECT 'Honda', 'Civic', 'Oriel 1.8 CVT', 1799, 2.0
  UNION ALL SELECT 'Kia', 'Sportage', 'FWD', 1999, 2.0
  UNION ALL SELECT 'Hyundai', 'Tucson', 'GLS Sport', 1999, 2.0
) AS s ON s.Make = v.Make AND s.Model = v.Model
WHERE v.VehicleType = 'Used' AND v.OwnerUserId IS NULL
ON DUPLICATE KEY UPDATE Variant=VALUES(Variant), Transmission=VALUES(Transmission),
  EngineCapacityCc=VALUES(EngineCapacityCc), GroupDiscountPercent=VALUES(GroupDiscountPercent);

-- Verify after running (expect: version 8.0.x, autonexa listed,
-- 32 tables, 9 seed cars, 0 users until terminal create-admin):
-- SELECT VERSION();
-- SHOW DATABASES;
-- USE autonexa;
-- SHOW TABLES;
-- SELECT COUNT(*) AS Cars FROM Vehicles;
-- SELECT COUNT(*) AS Users FROM Users;
