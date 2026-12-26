-- =====================================================================
-- AutoNexa demo queries for the DATABASE teacher (MySQL Workbench).
-- Run AFTER the C# backend + phone have created real rows, so the
-- teacher sees live data move: login on phone -> row appears here.
-- Table names are the real schema names: the app "Cars" screen reads
-- Vehicles, the "Deals" screen reads GroupDeals. There is no table
-- literally named Cars or Deals.
-- Read-only SELECTs only. Safe to run any time.
-- =====================================================================

SELECT VERSION() AS MySQL_Version;
SHOW DATABASES;
USE autonexa;
SHOW TABLES;

-- 1. Users (Admin + buyers + dealers). PasswordHash/Salt are hashes,
--    never plain passwords. Role shows the one Admin.
SELECT UserId, FullName, Email, PhoneNumber, Role,
       IsEmailVerified, IsActive, FailedLoginCount, LockoutUntil,
       DateRegistered
FROM Users
ORDER BY UserId;

-- Login-400 diagnosis (exact email, role, verified, active, lockout).
-- Change the email to the one typed on the phone. 0 rows = that email
-- was never created in THIS MySQL database (old embedded DB users do
-- not move automatically). Stop repeated login tries: 5 fails lock.
SELECT UserId, FullName, Email, Role, IsEmailVerified, IsActive,
       FailedLoginCount, LockoutUntil
FROM Users
WHERE Email = 'autonexa.official.pk@gmail.com';

-- 2. Cars (Vehicles + NewCars details). Seed prices are samples until
--    Admin verifies them (see PriceSource).
SELECT v.VehicleId, v.Make, v.Model, n.Variant, v.`Year`, v.BasePrice,
       v.Colour, v.VehicleType, v.FuelType, v.Seats, v.IsAvailable,
       v.ApprovalStatus, v.PriceSource
FROM Vehicles v
LEFT JOIN NewCars n ON n.VehicleId = v.VehicleId
ORDER BY v.VehicleId;

-- 3. Deals (GroupDeals) with live joined-seat count.
SELECT d.DealId, CONCAT(v.Make, ' ', v.Model) AS Car, d.Status,
       d.TargetGroupSize,
       (SELECT COUNT(*) FROM Bookings b
         WHERE b.DealId = d.DealId AND b.Status <> 'Cancelled') AS Joined,
       d.DeadlineDate, d.NegotiatedPrice, d.DiscountPercent,
       d.SnapshotBasePrice, d.SnapshotCarName
FROM GroupDeals d
JOIN Vehicles v ON v.VehicleId = d.VehicleId
ORDER BY d.DealId DESC;

-- 4. Bookings with buyer, car and token status.
SELECT b.BookingId, u.FullName AS Buyer, u.Email,
       CONCAT(v.Make, ' ', v.Model) AS Car, b.Status AS BookingStatus,
       b.DeliveryStage, t.Amount AS TokenAmount, t.Status AS TokenStatus,
       b.BookingDate, b.TokenDeadline
FROM Bookings b
JOIN Users u ON u.UserId = b.BuyerId
JOIN GroupDeals d ON d.DealId = b.DealId
JOIN Vehicles v ON v.VehicleId = d.VehicleId
LEFT JOIN Tokens t ON t.BookingId = b.BookingId
ORDER BY b.BookingId DESC;

-- 5. JOIN for the teacher: Users -> Bookings -> GroupDeals -> Vehicles
--    (who joined which deal for which car, and what they paid).
SELECT u.UserId, u.FullName, u.Role,
       b.BookingId, b.Status AS BookingStatus,
       d.DealId, d.Status AS DealStatus, d.TargetGroupSize,
       v.VehicleId, CONCAT(v.Make, ' ', v.Model) AS Car, v.BasePrice,
       t.Amount AS TokenAmount, t.Status AS TokenStatus
FROM Users u
JOIN Bookings b ON b.BuyerId = u.UserId
JOIN GroupDeals d ON d.DealId = b.DealId
JOIN Vehicles v ON v.VehicleId = d.VehicleId
LEFT JOIN Tokens t ON t.BookingId = b.BookingId
ORDER BY b.BookingId DESC;

-- 6. Money trail: payments + receipts (receipt only after Admin
--    verifies proof; PendingVerification = no money marked paid).
SELECT p.PaymentId, p.BookingId, p.PaymentType, p.Amount, p.Status,
       p.ReceiptNumber, r.ReceiptId, r.IssuedDate, r.IssuedTo
FROM Payments p
LEFT JOIN Receipts r ON r.PaymentId = p.PaymentId
ORDER BY p.PaymentId DESC;

-- 7. Dealer quotes for deals.
SELECT q.QuoteId, u.FullName AS Dealer, q.DealId,
       CONCAT(v.Make, ' ', v.Model) AS Car, q.QuotedPrice,
       q.DiscountPercent, q.ValidUntil, q.Status
FROM Quotes q
JOIN Users u ON u.UserId = q.DealerId
JOIN GroupDeals d ON d.DealId = q.DealId
JOIN Vehicles v ON v.VehicleId = d.VehicleId
ORDER BY q.QuoteId DESC;

-- 8. Row counts for every main table (quick viva summary).
SELECT 'Users' AS TableName, COUNT(*) AS RowsCount FROM Users
UNION ALL SELECT 'Vehicles (Cars)', COUNT(*) FROM Vehicles
UNION ALL SELECT 'GroupDeals (Deals)', COUNT(*) FROM GroupDeals
UNION ALL SELECT 'Bookings', COUNT(*) FROM Bookings
UNION ALL SELECT 'Tokens', COUNT(*) FROM Tokens
UNION ALL SELECT 'Payments', COUNT(*) FROM Payments
UNION ALL SELECT 'Quotes', COUNT(*) FROM Quotes
UNION ALL SELECT 'Receipts', COUNT(*) FROM Receipts
UNION ALL SELECT 'Notifications', COUNT(*) FROM Notifications
UNION ALL SELECT 'AuditLog', COUNT(*) FROM AuditLog;
