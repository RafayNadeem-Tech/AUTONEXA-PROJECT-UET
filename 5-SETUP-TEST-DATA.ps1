# 5-SETUP-TEST-DATA.ps1
# One-time test setup after cloning AutoNexa: real car pictures,
# TEST cars (28), 15 open TEST group deals, Admin account
# (autonexa.official.pk@gmail.com, created here if missing), ONE
# test buyer with YOUR real email, 18 sample buyers + 15 dealers spread across
# the group deals, sample dealers/users, and sample data so every
# feature can be checked at once.
# PASSWORDS ARE NEVER IN THE REPO: you type/generate them here at
# setup time and the backend hashes them into the database.
#
# Run from the repo root in PowerShell AFTER: schema created,
# autonexa_app user created, Admin created (README steps 1-3).
# Safe to run twice: no duplicate cars, pictures, deals or accounts.
# Sample-account passwords are generated on THIS computer, printed
# once and saved to TEST-ACCOUNTS.txt (gitignored, never commit it).
# Sample login OTP: start backend with AUTONEXA_LOCAL_TEST_OTP=true
# and read the OTP from the backend console (local test only).
#
# Forgot the test buyer password? Re-run with the reset switch and
# type RESET when asked:
#   .\5-SETUP-TEST-DATA.ps1 -ResetTestBuyerPassword
# Already have your own buyer account? Skip the test buyer:
#   .\5-SETUP-TEST-DATA.ps1 -SkipTestBuyer

param(
    [switch]$ResetTestBuyerPassword,
    # Skip the ONE test buyer (no email/password prompt, no test-buyer
    # sample data). Admin, 18 sample buyers, 15 dealers, cars and
    # deals are still created. Use when you already have a buyer.
    [switch]$SkipTestBuyer,
    # Main approved sample dealer email. Default is fictional.
    # Later, pass a real dealer email here, for example:
    #   .\5-SETUP-TEST-DATA.ps1 -DealerEmail dealer@gmail.com
    # Its password is still generated locally and hashed into the DB.
    [string]$DealerEmail = "dealer.approved@sample.autonexa.test"
)

$ErrorActionPreference = "Stop"
$repoRoot = $PSScriptRoot
$mysqlExe = "C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe"
$imageDir = Join-Path $repoRoot "database\test-data\images"
$uploadRoot = if ($env:AUTONEXA_UPLOAD_DIR) { $env:AUTONEXA_UPLOAD_DIR } else { Join-Path $repoRoot "uploads" }
if (-not [System.IO.Path]::IsPathRooted($uploadRoot)) {
    $uploadRoot = Join-Path $repoRoot $uploadRoot
}
$uploadDir = Join-Path $uploadRoot "cars"

if (-not (Test-Path -LiteralPath $mysqlExe)) {
    throw "mysql.exe was not found at: $mysqlExe (install MySQL Server 8.0 first)"
}
if (-not (Test-Path -LiteralPath $imageDir)) {
    throw "Test pictures are missing: $imageDir (run this script from a full clone)"
}

$imageNames = @(
    "suzuki-alto.jpg", "suzuki-cultus.jpg", "suzuki-wagon-r.jpg",
    "honda-city.jpg", "toyota-yaris.jpg", "toyota-corolla.jpg",
    "honda-civic.jpg", "kia-sportage.jpg", "hyundai-tucson.jpg",
    "suzuki-swift.jpg", "used-suzuki-mehran.jpg",
    "used-toyota-corolla.jpg", "used-suzuki-bolan.jpg"
)
foreach ($name in $imageNames) {
    if (-not (Test-Path -LiteralPath (Join-Path $imageDir $name))) {
        throw "Picture is missing: $name"
    }
}

function Read-Secret([string]$prompt) {
    $secure = Read-Host $prompt -AsSecureString
    return [System.Net.NetworkCredential]::new('', $secure).Password
}

# Strong random password generated locally (never in the repo).
# Avoids the words sample/test/buyer/dealer so password policy passes.
function New-SamplePassword {
    $upper = "ABCDEFGHJKLMNPQRSTUVWXYZ"
    $lower = "abcdefghjkmnpqrstuvwxyz"
    $digit = "23456789"
    $symbol = "!@#$%*"
    $all = $upper + $lower + $digit + $symbol
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        while ($true) {
            $chars = @(
                $upper[(Get-RandomIndex $rng $upper.Length)],
                $lower[(Get-RandomIndex $rng $lower.Length)],
                $digit[(Get-RandomIndex $rng $digit.Length)],
                $symbol[(Get-RandomIndex $rng $symbol.Length)]
            )
            for ($i = 0; $i -lt 12; $i++) {
                $chars += $all[(Get-RandomIndex $rng $all.Length)]
            }
            # Shuffle so required characters are not always first.
            for ($i = $chars.Count - 1; $i -gt 0; $i--) {
                $j = Get-RandomIndex $rng ($i + 1)
                $tmp = $chars[$i]; $chars[$i] = $chars[$j]; $chars[$j] = $tmp
            }
            $password = -join $chars
            if ($password -notmatch '(?i)sample|test|buyer|dealer') {
                return $password
            }
        }
    }
    finally { $rng.Dispose() }
}
function Get-RandomIndex($rng, [int]$maxExclusive) {
    $bytes = New-Object byte[] 4
    $rng.GetBytes($bytes)
    return [System.BitConverter]::ToUInt32($bytes, 0) % $maxExclusive
}

# ---- Ask everything first, before changing anything ----
Write-Host "AutoNexa test setup. Passwords are typed hidden and never saved."
$dbPassword = Read-Secret "PASSWORD 2 - Type the autonexa_app project-database password"
$DealerEmail = $DealerEmail.Trim().ToLowerInvariant()
if ($DealerEmail -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') {
    throw "DealerEmail does not look correct. Nothing was changed."
}
$buyerEmail = $null
$buyerPassword = $null
if ($SkipTestBuyer -and $ResetTestBuyerPassword) {
    throw "Use only one of -SkipTestBuyer and -ResetTestBuyerPassword. Nothing was changed."
}
if (-not $SkipTestBuyer) {
    $buyerEmail = (Read-Host "Test buyer email (your real email, OTP will come here)").Trim().ToLowerInvariant()
    if ($buyerEmail -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') {
        throw "That email does not look correct. Run the script again."
    }
    $buyerPassword = Read-Secret "Choose the test buyer password (10+ chars, upper, lower, digit, symbol; must not contain the word Test or your email name)"
    $buyerPassword2 = Read-Secret "Type the test buyer password again"
    if ($buyerPassword -ne $buyerPassword2) {
        throw "Test buyer passwords do not match. Run the script again."
    }
    $buyerPassword2 = $null
    if ($ResetTestBuyerPassword) {
        $confirm = Read-Host "Reset the EXISTING test buyer password? Type RESET to confirm"
        if ($confirm -ne "RESET") { throw "Reset not confirmed. Nothing was changed." }
    }
    # Same password rules as the backend, checked before any change.
    $emailLocal = $buyerEmail.Split('@')[0]
    if ($buyerPassword.Length -lt 10 -or $buyerPassword.Length -gt 128 -or
        $buyerPassword -notmatch '[A-Z]' -or $buyerPassword -notmatch '[a-z]' -or
        $buyerPassword -notmatch '[0-9]' -or $buyerPassword -notmatch '[^A-Za-z0-9]' -or
        $buyerPassword -match '(?i)test' -or
        ($emailLocal.Length -ge 3 -and $buyerPassword.ToLowerInvariant().Contains($emailLocal))) {
        throw "Test buyer password is weak. Use 10+ characters with upper, lower, digit and symbol. It must not contain the word Test or your email name. Nothing was changed."
    }
    # Preflight: the email must be new, or already the sample test buyer.
    # A real Buyer/Admin/Dealer account is never touched by test setup.
    $escapedEmailPre = $buyerEmail.Replace('\', '\\').Replace("'", "''")
    try {
        $env:MYSQL_PWD = $dbPassword
        $existingAccount = [string]("SELECT CONCAT(Role,'|',FullName) FROM autonexa.Users WHERE Email='$escapedEmailPre';" |
            & $mysqlExe -u autonexa_app --default-character-set=utf8mb4 -N -B | Select-Object -First 1)
        if ($LASTEXITCODE -ne 0) {
            throw "Could not check the test buyer email. Check Password 2 and that MySQL80 is running. Nothing was changed."
        }
    }
    finally {
        Remove-Item Env:MYSQL_PWD -ErrorAction SilentlyContinue
    }
    if ($existingAccount -and $existingAccount -ne "Buyer|Test Buyer (Sample)") {
        throw "That email already belongs to another account ($existingAccount). Choose a different email for the test buyer. Nothing was changed."
    }
} else {
    Write-Host "Skipping test buyer. Your existing buyer account is not touched."
}

# Admin account: autonexa.official.pk@gmail.com. Created here only
# if no Admin exists yet. Password is typed at a hidden prompt and
# hashed into the database by the backend; never stored in the repo.
$adminEmail = "autonexa.official.pk@gmail.com"
$adminPassword = $null
$adminPhone = $null
try {
    $env:MYSQL_PWD = $dbPassword
    $adminCount = [string]("SELECT COUNT(*) FROM autonexa.Users WHERE Role='Admin';" |
        & $mysqlExe -u autonexa_app --default-character-set=utf8mb4 -N -B | Select-Object -First 1)
    if ($LASTEXITCODE -ne 0) { throw "Could not check the Admin account. Nothing was changed." }
}
finally { Remove-Item Env:MYSQL_PWD -ErrorAction SilentlyContinue }
if ($adminCount -eq "0") {
    Write-Host "No Admin exists yet. Creating Admin $adminEmail"
    $adminPhone = (Read-Host "Admin phone number (for example +92 300 1234567)").Trim()
    $adminPassword = Read-Secret "PASSWORD 4 - Choose the Admin login password (10+ chars, upper, lower, digit, symbol)"
    $adminPassword2 = Read-Secret "Type the Admin login password again"
    if ($adminPassword -ne $adminPassword2) {
        throw "Admin passwords do not match. Run the script again. Nothing was changed."
    }
    $adminPassword2 = $null
} else {
    Write-Host "Admin already exists. Keeping it. Login: $adminEmail"
}

# Copy the real car pictures into the backend uploads folder.
New-Item -ItemType Directory -Force -Path $uploadDir | Out-Null
foreach ($name in $imageNames) {
    Copy-Item -LiteralPath (Join-Path $imageDir $name) `
        -Destination (Join-Path $uploadDir $name) -Force
}
Write-Host "Pictures copied to $uploadDir"

# ---- Car catalogue SQL (TEST prices, Admin must verify) ----
$carsSqlTemplate = @'
SET NAMES utf8mb4;
USE autonexa;
START TRANSACTION;

-- 1. Convert/update the 9 seed cars to good-condition USED cars.
--    AutoNexa deals in used cars: company price for a new car is fixed,
--    but a used-car asking price can be bargained with good dealers.
--    Every price is a TEST sample asking price, not a live market claim.
UPDATE Vehicles SET City='Lahore', Colour='Silver',
  `Year`=2021, BasePrice=2400000, VehicleType='Used',
  Features='TEST DATA. 660cc city car. Automatic AGS. Air conditioner. Power steering. Good fuel average for daily city drive.',
  PriceSource='TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  PriceDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  ConditionNotes='TEST used car, good condition sample. Inspection is important before buying. Picture shows the same model and colour family.',
  UpdatedDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE Make='Suzuki' AND Model='Alto' AND VehicleType IN ('New','Used') AND OwnerUserId IS NULL;

UPDATE Vehicles SET City='Karachi', Colour='Silver',
  `Year`=2021, BasePrice=2950000, VehicleType='Used',
  Features='TEST DATA. 1000cc hatchback. Automatic AGS. Air conditioner. Power windows. Alloy wheels in picture.',
  PriceSource='TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  PriceDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  ConditionNotes='TEST used car, good condition sample. Inspection is important before buying. Cultus is the Celerio shape sold in Pakistan.',
  UpdatedDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE Make='Suzuki' AND Model='Cultus' AND VehicleType IN ('New','Used') AND OwnerUserId IS NULL;

UPDATE Vehicles SET City='Islamabad', Colour='Red',
  `Year`=2020, BasePrice=2400000, VehicleType='Used',
  Features='TEST DATA. Tall family hatchback. Automatic AGS. Air conditioner. High seating position. Easy to park.',
  PriceSource='TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  PriceDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  ConditionNotes='TEST used car, good condition sample. Inspection is important before buying. Picture shows the same model and colour family.',
  UpdatedDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE Make='Suzuki' AND Model='Wagon R' AND VehicleType IN ('New','Used') AND OwnerUserId IS NULL;

UPDATE Vehicles SET City='Lahore', Colour='White',
  `Year`=2021, BasePrice=3950000, VehicleType='Used',
  Features='TEST DATA. Family sedan. CVT automatic. Air conditioner. Cruise control on higher variants. Large boot.',
  PriceSource='TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  PriceDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  ConditionNotes='TEST used car, good condition sample. Inspection is important before buying. Picture shows the same model generation.',
  UpdatedDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE Make='Honda' AND Model='City' AND VehicleType IN ('New','Used') AND OwnerUserId IS NULL;

UPDATE Vehicles SET City='Faisalabad', Colour='White',
  `Year`=2021, BasePrice=3950000, VehicleType='Used',
  Features='TEST DATA. Family sedan. CVT automatic. Air conditioner. Good fuel average. Comfortable rear seat.',
  PriceSource='TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  PriceDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  ConditionNotes='TEST used car, good condition sample. Inspection is important before buying. Picture shows the same sedan shape.',
  UpdatedDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE Make='Toyota' AND Model='Yaris' AND VehicleType IN ('New','Used') AND OwnerUserId IS NULL;

UPDATE Vehicles SET City='Lahore', Colour='White',
  `Year`=2020, BasePrice=4800000, VehicleType='Used',
  Features='TEST DATA. Altis family sedan. CVT automatic. Air conditioner. Strong resale value in Pakistan.',
  PriceSource='TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  PriceDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  ConditionNotes='TEST used car, good condition sample. Inspection is important before buying. Picture shows Corolla Altis.',
  UpdatedDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE Make='Toyota' AND Model='Corolla' AND `Year`<>2017 AND VehicleType IN ('New','Used') AND OwnerUserId IS NULL; -- keep the separate 2017 TEST Corolla on re-run

UPDATE Vehicles SET City='Karachi', Colour='White',
  `Year`=2020, BasePrice=5350000, VehicleType='Used',
  Features='TEST DATA. Premium sedan. CVT automatic. Turbo engine family. Honda Sensing on higher variants.',
  PriceSource='TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  PriceDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  ConditionNotes='TEST used car, good condition sample. Inspection is important before buying. Picture shows the current Civic sedan generation.',
  UpdatedDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE Make='Honda' AND Model='Civic' AND VehicleType IN ('New','Used') AND OwnerUserId IS NULL;

UPDATE Vehicles SET City='Islamabad', Colour='White',
  `Year`=2020, BasePrice=5350000, VehicleType='Used',
  Features='TEST DATA. Family SUV. Automatic. Air conditioner. High ground clearance. Large luggage space.',
  PriceSource='TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  PriceDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  ConditionNotes='TEST used car, good condition sample. Inspection is important before buying. Picture shows the current Sportage shape.',
  UpdatedDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE Make='Kia' AND Model='Sportage' AND VehicleType IN ('New','Used') AND OwnerUserId IS NULL;

UPDATE Vehicles SET City='Rawalpindi', Colour='Red',
  `Year`=2021, BasePrice=5550000, VehicleType='Used',
  Features='TEST DATA. Family SUV. Automatic. Air conditioner. Panoramic roof on higher variants. Large luggage space.',
  PriceSource='TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  PriceDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  ConditionNotes='TEST used car, good condition sample. Inspection is important before buying. Picture shows the current Tucson shape in red.',
  UpdatedDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE Make='Hyundai' AND Model='Tucson' AND VehicleType IN ('New','Used') AND OwnerUserId IS NULL;

-- 2. Add Suzuki Swift as a used test car (only if it is not there yet).
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Suzuki','Swift',2022,3650000,'Red',1,'Used','Petrol',5,'Multan',
  'TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST DATA. Hatchback. CVT automatic. Air conditioner. Push start on GLX variant.',
  'TEST used car, good condition sample. Inspection is important before buying. Picture shows Swift in red.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),NULL,'Approved'
WHERE NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE Make='Suzuki' AND Model='Swift' AND VehicleType IN ('New','Used') AND OwnerUserId IS NULL);


-- Existing Swift from an older setup becomes used too.
UPDATE Vehicles SET `Year`=2022, BasePrice=3650000, VehicleType='Used',
  PriceSource='TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  ConditionNotes='TEST used car, good condition sample. Inspection is important before buying.'
WHERE Make='Suzuki' AND Model='Swift' AND OwnerUserId IS NULL;

-- Mileage/condition for the 10 catalogue used cars (upsert = rerun safe).
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,58000,'Good (TEST sample)','Inspection needed',NULL,NULL,1
FROM Vehicles v WHERE v.Make='Suzuki' AND v.Model='Alto' AND v.`Year`=2021 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
ORDER BY v.VehicleId LIMIT 1
ON DUPLICATE KEY UPDATE MileageKm=VALUES(MileageKm), `Condition`=VALUES(`Condition`), InspectionStatus=VALUES(InspectionStatus);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,62000,'Good (TEST sample)','Inspection needed',NULL,NULL,1
FROM Vehicles v WHERE v.Make='Suzuki' AND v.Model='Cultus' AND v.`Year`=2021 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
ORDER BY v.VehicleId LIMIT 1
ON DUPLICATE KEY UPDATE MileageKm=VALUES(MileageKm), `Condition`=VALUES(`Condition`), InspectionStatus=VALUES(InspectionStatus);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,71000,'Good (TEST sample)','Inspection needed',NULL,NULL,1
FROM Vehicles v WHERE v.Make='Suzuki' AND v.Model='Wagon R' AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
ORDER BY v.VehicleId LIMIT 1
ON DUPLICATE KEY UPDATE MileageKm=VALUES(MileageKm), `Condition`=VALUES(`Condition`), InspectionStatus=VALUES(InspectionStatus);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,54000,'Good (TEST sample)','Inspection needed',NULL,NULL,1
FROM Vehicles v WHERE v.Make='Honda' AND v.Model='City' AND v.`Year`=2021 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
ORDER BY v.VehicleId LIMIT 1
ON DUPLICATE KEY UPDATE MileageKm=VALUES(MileageKm), `Condition`=VALUES(`Condition`), InspectionStatus=VALUES(InspectionStatus);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,49000,'Good (TEST sample)','Inspection needed',NULL,NULL,1
FROM Vehicles v WHERE v.Make='Toyota' AND v.Model='Yaris' AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
ORDER BY v.VehicleId LIMIT 1
ON DUPLICATE KEY UPDATE MileageKm=VALUES(MileageKm), `Condition`=VALUES(`Condition`), InspectionStatus=VALUES(InspectionStatus);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,68000,'Good (TEST sample)','Inspection needed',NULL,NULL,1
FROM Vehicles v WHERE v.Make='Toyota' AND v.Model='Corolla' AND v.`Year`=2020 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
ORDER BY v.VehicleId LIMIT 1
ON DUPLICATE KEY UPDATE MileageKm=VALUES(MileageKm), `Condition`=VALUES(`Condition`), InspectionStatus=VALUES(InspectionStatus);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,61000,'Good (TEST sample)','Inspection needed',NULL,NULL,1
FROM Vehicles v WHERE v.Make='Honda' AND v.Model='Civic' AND v.`Year`=2020 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
ORDER BY v.VehicleId LIMIT 1
ON DUPLICATE KEY UPDATE MileageKm=VALUES(MileageKm), `Condition`=VALUES(`Condition`), InspectionStatus=VALUES(InspectionStatus);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,72000,'Good (TEST sample)','Inspection needed',NULL,NULL,1
FROM Vehicles v WHERE v.Make='Kia' AND v.Model='Sportage' AND v.`Year`=2020 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
ORDER BY v.VehicleId LIMIT 1
ON DUPLICATE KEY UPDATE MileageKm=VALUES(MileageKm), `Condition`=VALUES(`Condition`), InspectionStatus=VALUES(InspectionStatus);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,55000,'Good (TEST sample)','Inspection needed',NULL,NULL,1
FROM Vehicles v WHERE v.Make='Hyundai' AND v.Model='Tucson' AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
ORDER BY v.VehicleId LIMIT 1
ON DUPLICATE KEY UPDATE MileageKm=VALUES(MileageKm), `Condition`=VALUES(`Condition`), InspectionStatus=VALUES(InspectionStatus);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,38000,'Good (TEST sample)','Inspection needed',NULL,NULL,1
FROM Vehicles v WHERE v.Make='Suzuki' AND v.Model='Swift' AND v.`Year`=2022 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
ORDER BY v.VehicleId LIMIT 1
ON DUPLICATE KEY UPDATE MileageKm=VALUES(MileageKm), `Condition`=VALUES(`Condition`), InspectionStatus=VALUES(InspectionStatus);

-- 3. Add three clearly TEST used cars. No registration or chassis
--    numbers are invented; those columns stay NULL.
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Suzuki','Mehran',2001,450000,'Silver',1,'Used','Petrol',5,'Peshawar',
  'TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST used listing. Small budget car. Manual gear. Simple and cheap to maintain.',
  'TEST listing only. Old car. Buyer must inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),NULL,'Approved'
WHERE NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE Make='Suzuki' AND Model='Mehran' AND `Year`=2001
    AND VehicleType='Used' AND OwnerUserId IS NULL);

INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Toyota','Corolla',2017,4200000,'Grey',1,'Used','Petrol',5,'Lahore',
  'TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST used listing. Family sedan. Automatic. Air conditioner. Alloy wheels.',
  'TEST listing only. Buyer must inspect and verify documents before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),NULL,'Approved'
WHERE NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE Make='Toyota' AND Model='Corolla' AND `Year`=2017
    AND VehicleType='Used' AND OwnerUserId IS NULL);

INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Suzuki','Bolan',1997,650000,'Blue',1,'Used','Petrol',7,'Hyderabad',
  'TEST sample below PakWheels average checked 2027-01-01 - Admin must verify real price',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST used listing. Van shape. Manual gear. Good for family or small business load.',
  'TEST listing only. Old van. Buyer must inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),NULL,'Approved'
WHERE NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE Make='Suzuki' AND Model='Bolan' AND `Year`=1997
    AND VehicleType='Used' AND OwnerUserId IS NULL);

INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus,
  RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,185000,'TEST - old, inspection needed','Not inspected',NULL,NULL,3
FROM Vehicles v
WHERE v.Make='Suzuki' AND v.Model='Mehran' AND v.`Year`=2001
  AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId)
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus,
  RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,118500,'TEST - good, inspection needed','Not inspected',NULL,NULL,2
FROM Vehicles v
WHERE v.Make='Toyota' AND v.Model='Corolla' AND v.`Year`=2017
  AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId)
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus,
  RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId,210000,'TEST - old, inspection needed','Not inspected',NULL,NULL,4
FROM Vehicles v
WHERE v.Make='Suzuki' AND v.Model='Bolan' AND v.`Year`=1997
  AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId)
ORDER BY v.VehicleId LIMIT 1;

-- 4. One main real picture per car. StoredPath is relative to the
--    backend uploads folder, exactly as the backend resolves it.
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'suzuki-alto.jpg','image/jpeg',{{SIZE:suzuki-alto.jpg}},
  'cars/suzuki-alto.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:suzuki-alto.jpg}}'
FROM Vehicles v
WHERE v.Make='Suzuki' AND v.Model='Alto' AND v.`Year`=2021 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/suzuki-alto.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'suzuki-cultus.jpg','image/jpeg',{{SIZE:suzuki-cultus.jpg}},
  'cars/suzuki-cultus.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:suzuki-cultus.jpg}}'
FROM Vehicles v
WHERE v.Make='Suzuki' AND v.Model='Cultus' AND v.`Year`=2021 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/suzuki-cultus.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'suzuki-wagon-r.jpg','image/jpeg',{{SIZE:suzuki-wagon-r.jpg}},
  'cars/suzuki-wagon-r.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:suzuki-wagon-r.jpg}}'
FROM Vehicles v
WHERE v.Make='Suzuki' AND v.Model='Wagon R' AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/suzuki-wagon-r.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'honda-city.jpg','image/jpeg',{{SIZE:honda-city.jpg}},
  'cars/honda-city.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:honda-city.jpg}}'
FROM Vehicles v
WHERE v.Make='Honda' AND v.Model='City' AND v.`Year`=2021 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/honda-city.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'toyota-yaris.jpg','image/jpeg',{{SIZE:toyota-yaris.jpg}},
  'cars/toyota-yaris.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:toyota-yaris.jpg}}'
FROM Vehicles v
WHERE v.Make='Toyota' AND v.Model='Yaris' AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/toyota-yaris.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'toyota-corolla.jpg','image/jpeg',{{SIZE:toyota-corolla.jpg}},
  'cars/toyota-corolla.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:toyota-corolla.jpg}}'
FROM Vehicles v
WHERE v.Make='Toyota' AND v.Model='Corolla' AND v.`Year`=2020 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/toyota-corolla.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'honda-civic.jpg','image/jpeg',{{SIZE:honda-civic.jpg}},
  'cars/honda-civic.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:honda-civic.jpg}}'
FROM Vehicles v
WHERE v.Make='Honda' AND v.Model='Civic' AND v.`Year`=2020 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/honda-civic.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'kia-sportage.jpg','image/jpeg',{{SIZE:kia-sportage.jpg}},
  'cars/kia-sportage.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:kia-sportage.jpg}}'
FROM Vehicles v
WHERE v.Make='Kia' AND v.Model='Sportage' AND v.`Year`=2020 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/kia-sportage.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'hyundai-tucson.jpg','image/jpeg',{{SIZE:hyundai-tucson.jpg}},
  'cars/hyundai-tucson.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:hyundai-tucson.jpg}}'
FROM Vehicles v
WHERE v.Make='Hyundai' AND v.Model='Tucson' AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/hyundai-tucson.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'suzuki-swift.jpg','image/jpeg',{{SIZE:suzuki-swift.jpg}},
  'cars/suzuki-swift.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:suzuki-swift.jpg}}'
FROM Vehicles v
WHERE v.Make='Suzuki' AND v.Model='Swift' AND v.`Year`=2022 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/suzuki-swift.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'used-suzuki-mehran.jpg','image/jpeg',{{SIZE:used-suzuki-mehran.jpg}},
  'cars/used-suzuki-mehran.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:used-suzuki-mehran.jpg}}'
FROM Vehicles v
WHERE v.Make='Suzuki' AND v.Model='Mehran' AND v.`Year`=2001
  AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/used-suzuki-mehran.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'used-toyota-corolla.jpg','image/jpeg',{{SIZE:used-toyota-corolla.jpg}},
  'cars/used-toyota-corolla.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:used-toyota-corolla.jpg}}'
FROM Vehicles v
WHERE v.Make='Toyota' AND v.Model='Corolla' AND v.`Year`=2017
  AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/used-toyota-corolla.jpg')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'used-suzuki-bolan.jpg','image/jpeg',{{SIZE:used-suzuki-bolan.jpg}},
  'cars/used-suzuki-bolan.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:used-suzuki-bolan.jpg}}'
FROM Vehicles v
WHERE v.Make='Suzuki' AND v.Model='Bolan' AND v.`Year`=1997
  AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.StoredPath='cars/used-suzuki-bolan.jpg')
ORDER BY v.VehicleId LIMIT 1;

-- Keep size/hash correct and make the test picture the main picture,
-- also when the script runs a second time.
UPDATE CarImages SET SizeBytes={{SIZE:suzuki-alto.jpg}}, FileHash='{{HASH:suzuki-alto.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/suzuki-alto.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:suzuki-cultus.jpg}}, FileHash='{{HASH:suzuki-cultus.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/suzuki-cultus.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:suzuki-wagon-r.jpg}}, FileHash='{{HASH:suzuki-wagon-r.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/suzuki-wagon-r.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:honda-city.jpg}}, FileHash='{{HASH:honda-city.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/honda-city.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:toyota-yaris.jpg}}, FileHash='{{HASH:toyota-yaris.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/toyota-yaris.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:toyota-corolla.jpg}}, FileHash='{{HASH:toyota-corolla.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/toyota-corolla.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:honda-civic.jpg}}, FileHash='{{HASH:honda-civic.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/honda-civic.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:kia-sportage.jpg}}, FileHash='{{HASH:kia-sportage.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/kia-sportage.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:hyundai-tucson.jpg}}, FileHash='{{HASH:hyundai-tucson.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/hyundai-tucson.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:suzuki-swift.jpg}}, FileHash='{{HASH:suzuki-swift.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/suzuki-swift.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:used-suzuki-mehran.jpg}}, FileHash='{{HASH:used-suzuki-mehran.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/used-suzuki-mehran.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:used-toyota-corolla.jpg}}, FileHash='{{HASH:used-toyota-corolla.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/used-toyota-corolla.jpg';
UPDATE CarImages SET SizeBytes={{SIZE:used-suzuki-bolan.jpg}}, FileHash='{{HASH:used-suzuki-bolan.jpg}}', IsMain=1, SortOrder=0 WHERE StoredPath='cars/used-suzuki-bolan.jpg';

-- 5. Open TEST group deals. Saving = SnapshotBasePrice - NegotiatedPrice.
INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,NULL,10,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 21 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*0.97),3.0,1.0,v.BasePrice,'TEST Suzuki Alto group deal'
FROM Vehicles v
WHERE v.Make='Suzuki' AND v.Model='Alto' AND v.`Year`=2021 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Suzuki Alto group deal' AND d.Status='Open')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,NULL,8,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 28 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*0.975),2.5,1.0,v.BasePrice,'TEST Suzuki Cultus group deal'
FROM Vehicles v
WHERE v.Make='Suzuki' AND v.Model='Cultus' AND v.`Year`=2021 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Suzuki Cultus group deal' AND d.Status='Open')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,NULL,8,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 28 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*0.975),2.5,1.0,v.BasePrice,'TEST Suzuki Swift group deal'
FROM Vehicles v
WHERE v.Make='Suzuki' AND v.Model='Swift' AND v.`Year`=2022 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Suzuki Swift group deal' AND d.Status='Open')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,NULL,6,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 30 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*0.98),2.0,1.0,v.BasePrice,'TEST Honda City group deal'
FROM Vehicles v
WHERE v.Make='Honda' AND v.Model='City' AND v.`Year`=2021 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Honda City group deal' AND d.Status='Open')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,NULL,5,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 35 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*0.975),2.5,1.0,v.BasePrice,'TEST Toyota Corolla group deal'
FROM Vehicles v
WHERE v.Make='Toyota' AND v.Model='Corolla' AND v.`Year`=2020 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Toyota Corolla group deal' AND d.Status='Open')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,NULL,5,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 35 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*0.98),2.0,1.0,v.BasePrice,'TEST Honda Civic group deal'
FROM Vehicles v
WHERE v.Make='Honda' AND v.Model='Civic' AND v.`Year`=2020 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Honda Civic group deal' AND d.Status='Open')
ORDER BY v.VehicleId LIMIT 1;

INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,NULL,4,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 42 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*0.98),2.0,1.0,v.BasePrice,'TEST Kia Sportage group deal'
FROM Vehicles v
WHERE v.Make='Kia' AND v.Model='Sportage' AND v.`Year`=2020 AND v.VehicleType='Used' AND v.OwnerUserId IS NULL
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Kia Sportage group deal' AND d.Status='Open')
ORDER BY v.VehicleId LIMIT 1;

-- Existing open TEST deals from an older setup: refresh asking price and
-- bargained group price from the used car, so saving stays honest.
UPDATE GroupDeals d JOIN Vehicles v ON v.VehicleId=d.VehicleId
SET d.SnapshotBasePrice=v.BasePrice,
    d.NegotiatedPrice=ROUND(v.BasePrice*(1-d.DiscountPercent/100))
WHERE d.Status='Open' AND d.SnapshotCarName LIKE 'TEST %group deal';

COMMIT;
'@

# ---- Test buyer sample-data SQL ----
$buyerSqlTemplate = @'
SET NAMES utf8mb4;
USE autonexa;
START TRANSACTION;

-- Sample data for the ONE test buyer created by the backend command
-- create-test-buyer. Everything is labelled TEST. No CNIC, no bank
-- details, no payment proof, no verified payment and no receipt.
SET @buyer = (SELECT UserId FROM Users WHERE Email='{{BUYER_EMAIL}}'
  AND Role='Buyer' AND FullName='Test Buyer (Sample)');
-- Sample identity status so Join Deal can be checked. No CNIC stored.
UPDATE Users SET IsEmailVerified=1, IsActive=1, IdentityStatus='Verified'
WHERE UserId=@buyer;

-- Buyer profile sample: budget + preferred model (no bank reference).
INSERT IGNORE INTO Buyers (BuyerId) SELECT @buyer WHERE @buyer IS NOT NULL;
UPDATE Buyers SET Budget=8000000, PreferredModel='Toyota Corolla (TEST sample)',
  IsFinanced=0, BankPreApprovalRef=NULL
WHERE BuyerId=@buyer;

-- Favourite cars: used Corolla + Civic.
INSERT IGNORE INTO FavouriteCars (UserId, VehicleId, CreatedDate)
SELECT @buyer, v.VehicleId, DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM Vehicles v
WHERE @buyer IS NOT NULL AND v.OwnerUserId IS NULL AND v.VehicleType='Used'
  AND ((v.Make='Toyota' AND v.Model='Corolla') OR (v.Make='Honda' AND v.Model='Civic'));

-- Wishlist deals: Corolla + Civic TEST group deals.
INSERT IGNORE INTO Wishlist (UserId, DealId, CreatedDate)
SELECT @buyer, d.DealId, DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM GroupDeals d
WHERE @buyer IS NOT NULL AND d.Status='Open'
  AND d.SnapshotCarName IN ('TEST Toyota Corolla group deal','TEST Honda Civic group deal');

-- Saved search (same FiltersJson shape the app saves).
INSERT INTO SavedSearches (UserId, Name, QueryText, FiltersJson, CreatedDate)
SELECT @buyer, 'TEST used Corolla under 60 lakh', 'Corolla',
  '{"type":"Used","make":"Toyota","fuel":"Petrol","transmission":"Automatic","sort":"priceAsc","minPrice":0,"maxPrice":6000000,"minYear":0,"maxYear":0}',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE @buyer IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM SavedSearches s
    WHERE s.UserId=@buyer AND s.Name='TEST used Corolla under 60 lakh');
-- Idempotent: an older setup row becomes Used / 60 lakh too.
UPDATE SavedSearches
SET QueryText='Corolla',
  FiltersJson='{"type":"Used","make":"Toyota","fuel":"Petrol","transmission":"Automatic","sort":"priceAsc","minPrice":0,"maxPrice":6000000,"minYear":0,"maxYear":0}'
WHERE UserId=@buyer AND Name='TEST used Corolla under 60 lakh';

-- One group-deal booking in the honest pending state, exactly like
-- JoinDeal creates it: Booking TokenPending + Token TokenPending +
-- Payment PendingVerification. NO money is marked paid or held.
SET @deal = (SELECT DealId FROM GroupDeals
  WHERE SnapshotCarName='TEST Toyota Corolla group deal' AND Status='Open'
  ORDER BY DealId LIMIT 1);
INSERT INTO Bookings (BuyerId, DealId, BookingDate, Status, DeliveryStage, UpdatedDate, TokenDeadline)
SELECT @buyer, @deal,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  'TokenPending', 'Booked',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(UTC_TIMESTAMP(),INTERVAL 48 HOUR),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE @buyer IS NOT NULL AND @deal IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Bookings b
    WHERE b.BuyerId=@buyer AND b.DealId=@deal AND b.Status<>'Cancelled');
SET @booking = (SELECT BookingId FROM Bookings
  WHERE BuyerId=@buyer AND DealId=@deal AND Status<>'Cancelled'
  ORDER BY BookingId LIMIT 1);
-- Keep the TEST seat checkable on re-run: refresh the 48h token
-- deadline while it is still TokenPending (no proof, no money).
UPDATE Bookings
SET TokenDeadline=DATE_FORMAT(DATE_ADD(UTC_TIMESTAMP(),INTERVAL 48 HOUR),'%Y-%m-%dT%H:%i:%s.0000000Z'),
    UpdatedDate=DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE BookingId=@booking AND Status='TokenPending';
INSERT INTO Tokens (BookingId, Amount, PaymentDate, Status)
SELECT @booking, 25000, NULL, 'TokenPending'
WHERE @booking IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Tokens t WHERE t.BookingId=@booking);
INSERT INTO Payments (BookingId, Amount, PaymentDate, Status, PaymentType, ReceivedBy)
SELECT @booking, 25000, NULL, 'PendingVerification', 'Token', NULL
WHERE @booking IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Payments p
    WHERE p.BookingId=@booking AND p.PaymentType='Token');

-- Support ticket + one sample reply (from Admin if one exists).
INSERT INTO SupportTickets (UserId, Subject, Message, Status, CreatedDate, Category)
SELECT @buyer, 'TEST: How does the group deal token work?',
  'TEST sample ticket. I joined the Corolla group deal. What happens next, and when is my token refundable?',
  'Answered', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'), 'General'
WHERE @buyer IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM SupportTickets t
    WHERE t.UserId=@buyer AND t.Subject='TEST: How does the group deal token work?');
SET @ticket = (SELECT TicketId FROM SupportTickets
  WHERE UserId=@buyer AND Subject='TEST: How does the group deal token work?'
  ORDER BY TicketId LIMIT 1);
SET @replier = COALESCE((SELECT UserId FROM Users WHERE Role='Admin' ORDER BY UserId LIMIT 1), @buyer);
INSERT INTO TicketReplies (TicketId, UserId, Message, CreatedDate)
SELECT @ticket, @replier,
  'TEST sample reply. Your seat is TokenPending. Admin confirms your join directly; no proof upload. Token stays pending, no money marked paid.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE @ticket IS NOT NULL AND @replier IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM TicketReplies r WHERE r.TicketId=@ticket);

-- Notifications the buyer sees after login.
INSERT INTO Notifications (UserId, Message, Type, SentDate, IsRead, RelatedDealId, RelatedBookingId)
SELECT @buyer,
  'TEST: Welcome to AutoNexa. Your Corolla group seat is TokenPending; Admin confirms your join, no money is marked paid yet.',
  'Info', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'), 0, @deal, @booking
WHERE @buyer IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Notifications n WHERE n.UserId=@buyer
    AND n.Message LIKE 'TEST: Welcome to AutoNexa%');
INSERT INTO Notifications (UserId, Message, Type, SentDate, IsRead, RelatedDealId, RelatedBookingId)
SELECT @buyer,
  'TEST: The Honda Civic group deal on your wishlist is open. Check the deadline in Deals.',
  'DealUpdate', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'), 0,
  (SELECT DealId FROM GroupDeals WHERE SnapshotCarName='TEST Honda Civic group deal' AND Status='Open' ORDER BY DealId LIMIT 1),
  NULL
WHERE @buyer IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Notifications n WHERE n.UserId=@buyer
    AND n.Message LIKE 'TEST: The Honda Civic group deal%');

-- Sample inspection report for the used Corolla (clearly TEST).
SET @usedCorolla = (SELECT VehicleId FROM Vehicles
  WHERE Make='Toyota' AND Model='Corolla' AND `Year`=2017
    AND VehicleType='Used' AND OwnerUserId IS NULL
  ORDER BY VehicleId LIMIT 1);
INSERT INTO Inspections (UsedCarId, InspectorName, InspectionDate,
  CheckpointsPassed, TotalCheckpoints, Result, ReportNotes, Checklist)
SELECT @usedCorolla, 'TEST Inspector (Sample)',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  42, 50, 'Conditional',
  'TEST sample report only. Engine and gear smooth. Tyres old. Buyer must inspect the real car before any deal.',
  'Engine: Pass\nGear: Pass\nBrakes: Pass\nTyres: Replace soon\nPaint: Minor marks\nDocuments: Verify before deal'
WHERE @usedCorolla IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Inspections i
    WHERE i.UsedCarId=@usedCorolla AND i.InspectorName='TEST Inspector (Sample)');
UPDATE UsedCars SET InspectionStatus='TEST report available'
WHERE VehicleId=@usedCorolla;

COMMIT;

-- Verification: catalogue + test buyer sample data.
SELECT COUNT(*) AS Vehicles FROM Vehicles;
SELECT COUNT(*) AS TestCarImages FROM CarImages WHERE StoredPath LIKE 'cars/%';
SELECT COUNT(*) AS OpenTestGroupDeals FROM GroupDeals
WHERE Status='Open' AND SnapshotCarName LIKE 'TEST %';
SELECT Email, Role, IsEmailVerified, ReferralCode FROM Users WHERE UserId=@buyer;
SELECT
  (SELECT COUNT(*) FROM FavouriteCars WHERE UserId=@buyer) AS FavouriteCars,
  (SELECT COUNT(*) FROM Wishlist WHERE UserId=@buyer) AS WishlistDeals,
  (SELECT COUNT(*) FROM SavedSearches WHERE UserId=@buyer) AS SavedSearches,
  (SELECT COUNT(*) FROM Bookings WHERE BuyerId=@buyer AND Status='TokenPending') AS PendingBookings,
  (SELECT COUNT(*) FROM SupportTickets WHERE UserId=@buyer) AS SupportTickets,
  (SELECT COUNT(*) FROM Notifications WHERE UserId=@buyer) AS Notifications;
SELECT SnapshotCarName, TargetGroupSize, DeadlineDate, SnapshotBasePrice,
  NegotiatedPrice, (SnapshotBasePrice-NegotiatedPrice) AS SavingPerCar
FROM GroupDeals
WHERE Status='Open' AND SnapshotCarName LIKE 'TEST %'
ORDER BY SavingPerCar DESC;
'@


# ---- Sample dealers/users + more feature data SQL ----
# Accounts themselves are created by the backend command
# create-sample-account (correct password hashing). This SQL only
# adds their profiles, applications, cars, quotes and bookings.
$sampleSqlTemplate = @'
SET NAMES utf8mb4;
USE autonexa;
START TRANSACTION;

SET @dealerOk = (SELECT UserId FROM Users WHERE Email='{{DEALER_EMAIL}}');
SET @dealerPend = (SELECT UserId FROM Users WHERE Email='dealer.pending@sample.autonexa.test');
SET @buyerOk = (SELECT UserId FROM Users WHERE Email='buyer.verified@sample.autonexa.test');
SET @buyerPend = (SELECT UserId FROM Users WHERE Email='buyer.pending@sample.autonexa.test');
SET @buyerInact = (SELECT UserId FROM Users WHERE Email='buyer.inactive@sample.autonexa.test');
SET @buyerNew = (SELECT UserId FROM Users WHERE Email='buyer.new@sample.autonexa.test');

-- Dealer profiles + applications (approved one + pending one for
-- Admin approve/reject checking).
INSERT IGNORE INTO Dealers (DealerId) SELECT @dealerOk WHERE @dealerOk IS NOT NULL;
UPDATE Dealers SET DealershipName='Sample Motors (TEST)', ShowroomAddress='TEST showroom address',
  City='Lahore', IsVerified=1, Rating=4.5, TotalDealsCompleted=3
WHERE DealerId=@dealerOk;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate, ReviewNote)
SELECT @dealerOk,'Sample Motors (TEST)','TEST showroom address','Lahore','+92 300 0000000',
  'TEST sample application. No real documents.','Approved',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'TEST approved sample'
WHERE @dealerOk IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@dealerOk AND ShopName='Sample Motors (TEST)');
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate)
SELECT @dealerPend,'Sample Pending Motors (TEST)','TEST address','Karachi','+92 300 0000000',
  'TEST sample application waiting for Admin review. No real documents.','Pending',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE @dealerPend IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@dealerPend AND ShopName='Sample Pending Motors (TEST)' AND Status='Pending');

-- Buyer profiles.
INSERT IGNORE INTO Buyers (BuyerId) SELECT @buyerOk WHERE @buyerOk IS NOT NULL;
INSERT IGNORE INTO Buyers (BuyerId) SELECT @buyerPend WHERE @buyerPend IS NOT NULL;
INSERT IGNORE INTO Buyers (BuyerId) SELECT @buyerInact WHERE @buyerInact IS NOT NULL;
INSERT IGNORE INTO Buyers (BuyerId) SELECT @buyerNew WHERE @buyerNew IS NOT NULL;
UPDATE Buyers SET Budget=6000000, PreferredModel='Honda City (TEST sample)' WHERE BuyerId=@buyerOk;
UPDATE Buyers SET Budget=4000000, PreferredModel='Suzuki Cultus (TEST sample)' WHERE BuyerId=@buyerPend;

-- Two dealer cars: one visible approved used car, one waiting for
-- Admin approval (Admin Cars approve/reject checking). Pictures
-- reuse the credited test photos already copied to uploads.
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Honda','Civic',2019,5000000,'White',1,'Used','Petrol',5,'Lahore',
  'TEST DATA - sample dealer car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@dealerOk,'Approved'
WHERE @dealerOk IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@dealerOk AND Make='Honda' AND Model='Civic' AND `Year`=2019);
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Toyota','Yaris',2021,3900000,'White',0,'Used','Petrol',5,'Lahore',
  'TEST DATA - sample dealer car waiting Admin approval',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer listing waiting for Admin approval.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@dealerOk,'Pending'
WHERE @dealerOk IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@dealerOk AND Make='Toyota' AND Model='Yaris' AND `Year`=2021);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus,
  RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 85000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@dealerOk AND v.Model='Civic' AND v.`Year`=2019
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus,
  RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 64000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@dealerOk AND v.Model='Yaris' AND v.`Year`=2021
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'honda-civic.jpg','image/jpeg',{{SIZE:honda-civic.jpg}},
  'cars/honda-civic.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:honda-civic.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@dealerOk AND v.Model='Civic' AND v.`Year`=2019
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId
    AND c.StoredPath='cars/honda-civic.jpg');
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes,
  StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'toyota-yaris.jpg','image/jpeg',{{SIZE:toyota-yaris.jpg}},
  'cars/toyota-yaris.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:toyota-yaris.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@dealerOk AND v.Model='Yaris' AND v.`Year`=2021
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId
    AND c.StoredPath='cars/toyota-yaris.jpg');

-- Dealer quotes (pending) + negotiation rows on two TEST deals.
INSERT INTO Quotes (DealerId, DealId, QuotedPrice, DiscountPercent, ValidUntil, DeliveryDays, Notes, Status)
SELECT @dealerOk, d.DealId, ROUND(d.SnapshotBasePrice*0.972), 2.8,
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 14 DAY),'%Y-%m-%d'), 55,
  'TEST sample quote from Sample Motors.', 'Pending'
FROM GroupDeals d
WHERE @dealerOk IS NOT NULL AND d.SnapshotCarName='TEST Toyota Corolla group deal' AND d.Status='Open'
  AND NOT EXISTS (SELECT 1 FROM Quotes q WHERE q.DealerId=@dealerOk AND q.DealId=d.DealId AND q.Status='Pending');
INSERT INTO Quotes (DealerId, DealId, QuotedPrice, DiscountPercent, ValidUntil, DeliveryDays, Notes, Status)
SELECT @dealerOk, d.DealId, ROUND(d.SnapshotBasePrice*0.978), 2.2,
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 14 DAY),'%Y-%m-%d'), 60,
  'TEST sample quote from Sample Motors.', 'Pending'
FROM GroupDeals d
WHERE @dealerOk IS NOT NULL AND d.SnapshotCarName='TEST Honda City group deal' AND d.Status='Open'
  AND NOT EXISTS (SELECT 1 FROM Quotes q WHERE q.DealerId=@dealerOk AND q.DealId=d.DealId AND q.Status='Pending');
INSERT IGNORE INTO Negotiations (DealId, RoundNumber, Status, LastUpdated)
SELECT DealId, 1, 'In Progress', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM GroupDeals WHERE SnapshotCarName IN
  ('TEST Toyota Corolla group deal','TEST Honda City group deal') AND Status='Open';

-- Bookings in varied honest states. Token always TokenPending or
-- Cancelled; no money marked paid, no receipt.
-- (a) verified buyer: Admin-confirmed join on City deal.
SET @cityDeal = (SELECT DealId FROM GroupDeals WHERE SnapshotCarName='TEST Honda City group deal' AND Status='Open' ORDER BY DealId LIMIT 1);
INSERT INTO Bookings (BuyerId, DealId, BookingDate, Status, DeliveryStage, UpdatedDate, TokenDeadline)
SELECT @buyerOk, @cityDeal, DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  'Confirmed','Booked',DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),NULL
WHERE @buyerOk IS NOT NULL AND @cityDeal IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Bookings b WHERE b.BuyerId=@buyerOk AND b.DealId=@cityDeal AND b.Status<>'Cancelled');
SET @b1 = (SELECT BookingId FROM Bookings WHERE BuyerId=@buyerOk AND DealId=@cityDeal AND Status<>'Cancelled' ORDER BY BookingId LIMIT 1);
INSERT INTO Tokens (BookingId, Amount, PaymentDate, Status)
SELECT @b1, 25000, NULL, 'TokenPending' WHERE @b1 IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Tokens t WHERE t.BookingId=@b1);
INSERT INTO Payments (BookingId, Amount, PaymentDate, Status, PaymentType, ReceivedBy)
SELECT @b1, 25000, NULL, 'PendingVerification', 'Token', NULL WHERE @b1 IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Payments p WHERE p.BookingId=@b1 AND p.PaymentType='Token');
-- (b) pending-identity buyer: waiting join on Cultus deal (Admin Joins queue).
SET @cultusDeal = (SELECT DealId FROM GroupDeals WHERE SnapshotCarName='TEST Suzuki Cultus group deal' AND Status='Open' ORDER BY DealId LIMIT 1);
INSERT INTO Bookings (BuyerId, DealId, BookingDate, Status, DeliveryStage, UpdatedDate, TokenDeadline)
SELECT @buyerPend, @cultusDeal, DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  'TokenPending','Booked',DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(UTC_TIMESTAMP(),INTERVAL 48 HOUR),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE @buyerPend IS NOT NULL AND @cultusDeal IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Bookings b WHERE b.BuyerId=@buyerPend AND b.DealId=@cultusDeal AND b.Status<>'Cancelled');
SET @b2 = (SELECT BookingId FROM Bookings WHERE BuyerId=@buyerPend AND DealId=@cultusDeal AND Status<>'Cancelled' ORDER BY BookingId LIMIT 1);
UPDATE Bookings SET TokenDeadline=DATE_FORMAT(DATE_ADD(UTC_TIMESTAMP(),INTERVAL 48 HOUR),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE BookingId=@b2 AND Status='TokenPending';
INSERT INTO Tokens (BookingId, Amount, PaymentDate, Status)
SELECT @b2, 25000, NULL, 'TokenPending' WHERE @b2 IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Tokens t WHERE t.BookingId=@b2);
INSERT INTO Payments (BookingId, Amount, PaymentDate, Status, PaymentType, ReceivedBy)
SELECT @b2, 25000, NULL, 'PendingVerification', 'Token', NULL WHERE @b2 IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Payments p WHERE p.BookingId=@b2 AND p.PaymentType='Token');
-- (c) verified buyer: cancelled booking on Swift deal.
SET @swiftDeal = (SELECT DealId FROM GroupDeals WHERE SnapshotCarName='TEST Suzuki Swift group deal' AND Status='Open' ORDER BY DealId LIMIT 1);
INSERT INTO Bookings (BuyerId, DealId, BookingDate, Status, DeliveryStage, UpdatedDate, TokenDeadline)
SELECT @buyerOk, @swiftDeal, DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  'Cancelled','Booked',DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),NULL
WHERE @buyerOk IS NOT NULL AND @swiftDeal IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Bookings b WHERE b.BuyerId=@buyerOk AND b.DealId=@swiftDeal);
SET @b3 = (SELECT BookingId FROM Bookings WHERE BuyerId=@buyerOk AND DealId=@swiftDeal ORDER BY BookingId LIMIT 1);
INSERT INTO Tokens (BookingId, Amount, PaymentDate, Status)
SELECT @b3, 25000, NULL, 'Cancelled' WHERE @b3 IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM Tokens t WHERE t.BookingId=@b3);

-- Wishlist/favourites + support + notifications for sample users.
INSERT IGNORE INTO FavouriteCars (UserId, VehicleId, CreatedDate)
SELECT @buyerOk, v.VehicleId, DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM Vehicles v WHERE @buyerOk IS NOT NULL AND v.OwnerUserId IS NULL
  AND v.Make='Honda' AND v.Model='City' AND v.VehicleType='Used';
INSERT IGNORE INTO Wishlist (UserId, DealId, CreatedDate)
SELECT @buyerOk, DealId, DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM GroupDeals WHERE @buyerOk IS NOT NULL AND Status='Open'
  AND SnapshotCarName='TEST Kia Sportage group deal';
INSERT INTO SupportTickets (UserId, Subject, Message, Status, CreatedDate, Category)
SELECT @dealerPend, 'TEST: Dealer application waiting',
  'TEST sample ticket from pending dealer. How long does Admin review take?',
  'Open', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'), 'Dealer'
WHERE @dealerPend IS NOT NULL AND NOT EXISTS (SELECT 1 FROM SupportTickets t
  WHERE t.UserId=@dealerPend AND t.Subject='TEST: Dealer application waiting');
INSERT INTO SupportTickets (UserId, Subject, Message, Status, CreatedDate, Category)
SELECT @buyerPend, 'TEST: Identity review pending',
  'TEST sample ticket. My CNIC review is pending. What should I do?',
  'Open', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'), 'Account'
WHERE @buyerPend IS NOT NULL AND NOT EXISTS (SELECT 1 FROM SupportTickets t
  WHERE t.UserId=@buyerPend AND t.Subject='TEST: Identity review pending');
INSERT INTO Notifications (UserId, Message, Type, SentDate, IsRead, RelatedDealId, RelatedBookingId)
SELECT @buyerOk, 'TEST: Admin confirmed your Honda City group join. Token is still pending, no money marked paid.',
  'DealUpdate', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'), 0, @cityDeal, @b1
WHERE @buyerOk IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Notifications n
  WHERE n.UserId=@buyerOk AND n.Message LIKE 'TEST: Admin confirmed your Honda City%');
INSERT INTO Notifications (UserId, Message, Type, SentDate, IsRead)
SELECT @dealerOk, 'TEST: Your sample quote on the Corolla group deal is Pending Admin review.',
  'Info', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'), 0
WHERE @dealerOk IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Notifications n
  WHERE n.UserId=@dealerOk AND n.Message LIKE 'TEST: Your sample quote%');
INSERT INTO Notifications (UserId, Message, Type, SentDate, IsRead)
SELECT @buyerPend, 'TEST: Your identity review is Pending. Admin will verify it in Users, Pending Review.',
  'Info', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'), 0
WHERE @buyerPend IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Notifications n
  WHERE n.UserId=@buyerPend AND n.Message LIKE 'TEST: Your identity review is Pending%');

-- Extra inspection report (Mehran) for feature checking.
SET @mehran = (SELECT VehicleId FROM Vehicles WHERE Make='Suzuki' AND Model='Mehran'
  AND `Year`=2001 AND VehicleType='Used' AND OwnerUserId IS NULL ORDER BY VehicleId LIMIT 1);
INSERT INTO Inspections (UsedCarId, InspectorName, InspectionDate,
  CheckpointsPassed, TotalCheckpoints, Result, ReportNotes, Checklist)
SELECT @mehran, 'TEST Inspector (Sample)',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  30, 50, 'Conditional',
  'TEST sample report only. Old car. Engine weak. Inspect the real car before any deal.',
  'Engine: Weak\nGear: Pass\nBrakes: Pass\nTyres: Replace\nDocuments: Verify before deal'
WHERE @mehran IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Inspections i
  WHERE i.UsedCarId=@mehran AND i.InspectorName='TEST Inspector (Sample)');


-- 18 sample buyers spread across the group deals, varied honest
-- states for scenario checking (waiting Admin confirm / confirmed /
-- cancelled). Token always pending or cancelled, no money paid.
INSERT INTO Bookings (BuyerId, DealId, BookingDate, Status, DeliveryStage, UpdatedDate, TokenDeadline)
SELECT u.UserId, d.DealId,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  m.Status, 'Booked',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  CASE WHEN m.Status='TokenPending'
    THEN DATE_FORMAT(DATE_ADD(UTC_TIMESTAMP(),INTERVAL 48 HOUR),'%Y-%m-%dT%H:%i:%s.0000000Z')
    ELSE NULL END
FROM (
  SELECT 'buyer01@sample.autonexa.test' AS Email,'TEST Suzuki Alto group deal' AS Deal,'TokenPending' AS Status
  UNION ALL SELECT 'buyer02@sample.autonexa.test','TEST Suzuki Alto group deal','Confirmed'
  UNION ALL SELECT 'buyer03@sample.autonexa.test','TEST Suzuki Cultus group deal','TokenPending'
  UNION ALL SELECT 'buyer04@sample.autonexa.test','TEST Suzuki Swift group deal','Confirmed'
  UNION ALL SELECT 'buyer05@sample.autonexa.test','TEST Suzuki Swift group deal','TokenPending'
  UNION ALL SELECT 'buyer06@sample.autonexa.test','TEST Honda City group deal','TokenPending'
  UNION ALL SELECT 'buyer07@sample.autonexa.test','TEST Honda City group deal','Confirmed'
  UNION ALL SELECT 'buyer08@sample.autonexa.test','TEST Toyota Corolla group deal','TokenPending'
  UNION ALL SELECT 'buyer09@sample.autonexa.test','TEST Toyota Corolla group deal','Confirmed'
  UNION ALL SELECT 'buyer10@sample.autonexa.test','TEST Honda Civic group deal','TokenPending'
  UNION ALL SELECT 'buyer11@sample.autonexa.test','TEST Kia Sportage group deal','Confirmed'
  UNION ALL SELECT 'buyer12@sample.autonexa.test','TEST Honda Civic group deal','Cancelled'
) m
JOIN Users u ON u.Email=m.Email
JOIN GroupDeals d ON d.SnapshotCarName=m.Deal AND d.Status='Open'
WHERE NOT EXISTS (SELECT 1 FROM Bookings b WHERE b.BuyerId=u.UserId AND b.DealId=d.DealId);
UPDATE Bookings b JOIN Users u ON u.UserId=b.BuyerId
SET b.TokenDeadline=DATE_FORMAT(DATE_ADD(UTC_TIMESTAMP(),INTERVAL 48 HOUR),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE u.Email LIKE 'buyer%@sample.autonexa.test' AND b.Status='TokenPending';
INSERT INTO Tokens (BookingId, Amount, PaymentDate, Status)
SELECT b.BookingId, 25000, NULL,
  CASE WHEN b.Status='Cancelled' THEN 'Cancelled' ELSE 'TokenPending' END
FROM Bookings b JOIN Users u ON u.UserId=b.BuyerId
WHERE u.Email LIKE 'buyer%@sample.autonexa.test'
  AND NOT EXISTS (SELECT 1 FROM Tokens tk WHERE tk.BookingId=b.BookingId);
INSERT INTO Payments (BookingId, Amount, PaymentDate, Status, PaymentType, ReceivedBy)
SELECT b.BookingId, 25000, NULL, 'PendingVerification', 'Token', NULL
FROM Bookings b JOIN Users u ON u.UserId=b.BuyerId
WHERE u.Email LIKE 'buyer%@sample.autonexa.test' AND b.Status<>'Cancelled'
  AND NOT EXISTS (SELECT 1 FROM Payments p WHERE p.BookingId=b.BookingId AND p.PaymentType='Token');
INSERT IGNORE INTO Buyers (BuyerId)
SELECT UserId FROM Users WHERE Email LIKE 'buyer%@sample.autonexa.test';
INSERT IGNORE INTO Wishlist (UserId, DealId, CreatedDate)
SELECT u.UserId, d.DealId, DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM Users u JOIN GroupDeals d
  ON d.SnapshotCarName='TEST Kia Sportage group deal' AND d.Status='Open'
WHERE u.Email IN ('buyer01@sample.autonexa.test','buyer06@sample.autonexa.test',
  'buyer10@sample.autonexa.test');
INSERT INTO Notifications (UserId, Message, Type, SentDate, IsRead)
SELECT UserId, 'TEST: Welcome sample buyer. Check Deals, Bookings and Wishlist.',
  'Info', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'), 0
FROM Users u WHERE u.Email LIKE 'buyer%@sample.autonexa.test'
  AND NOT EXISTS (SELECT 1 FROM Notifications n WHERE n.UserId=u.UserId
    AND n.Message LIKE 'TEST: Welcome sample buyer%');


-- 15 dealers in total: each has own car(s); approved dealers
-- also have their own group deal. Varied states for checking:
-- approved (main + 03-10), pending approval (pending + 11-13),
-- rejected application (14), inactive dealer (15).

SET @d03 = (SELECT UserId FROM Users WHERE Email='dealer03@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d03 WHERE @d03 IS NOT NULL AND 03 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 03 Motors (TEST)', City='Lahore',
  IsVerified=1, Rating=4.0
WHERE DealerId=@d03;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate, ReviewNote)
SELECT @d03,'Sample Dealer 03 Motors (TEST)','TEST address','Lahore','+92 300 0000000',
  'TEST sample approved application.','Approved',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'TEST approved sample'
WHERE @d03 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d03 AND ShopName='Sample Dealer 03 Motors (TEST)');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Suzuki','Alto',2023,2600000,'Silver',1,'Used','Petrol',5,'Lahore',
  'TEST DATA - sample dealer 03 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 03 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d03,'Approved'
WHERE @d03 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d03 AND Make='Suzuki' AND Model='Alto' AND `Year`=2023);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 49000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d03 AND v.Model='Alto' AND v.`Year`=2023
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'suzuki-alto.jpg','image/jpeg',{{SIZE:suzuki-alto.jpg}},'cars/suzuki-alto.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:suzuki-alto.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d03 AND v.Model='Alto' AND v.`Year`=2023
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/suzuki-alto.jpg');
INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,@d03,8,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 30 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*(1-3.0/100)),3.0,1.0,v.BasePrice,'TEST Dealer03 Suzuki Alto group deal'
FROM Vehicles v WHERE v.OwnerUserId=@d03 AND v.Model='Alto' AND v.`Year`=2023
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Dealer03 Suzuki Alto group deal' AND d.Status='Open');
INSERT INTO Quotes (DealerId, DealId, QuotedPrice, DiscountPercent, ValidUntil, DeliveryDays, Notes, Status)
SELECT @d03, d.DealId, ROUND(d.SnapshotBasePrice*0.975), 2.5,
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 14 DAY),'%Y-%m-%d'), 55,
  'TEST sample quote from Sample Dealer 03.', 'Pending'
FROM GroupDeals d
WHERE @d03 IS NOT NULL AND d.Status='Open'
  AND d.SnapshotCarName='TEST Toyota Corolla group deal'
  AND NOT EXISTS (SELECT 1 FROM Quotes q WHERE q.DealerId=@d03 AND q.DealId=d.DealId AND q.Status='Pending');
INSERT IGNORE INTO Negotiations (DealId, RoundNumber, Status, LastUpdated)
SELECT DealId, 1, 'In Progress', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM GroupDeals WHERE SnapshotCarName='TEST Dealer03 Suzuki Alto group deal' AND Status='Open';

SET @d04 = (SELECT UserId FROM Users WHERE Email='dealer04@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d04 WHERE @d04 IS NOT NULL AND 04 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 04 Motors (TEST)', City='Karachi',
  IsVerified=1, Rating=4.0
WHERE DealerId=@d04;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate, ReviewNote)
SELECT @d04,'Sample Dealer 04 Motors (TEST)','TEST address','Karachi','+92 300 0000000',
  'TEST sample approved application.','Approved',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'TEST approved sample'
WHERE @d04 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d04 AND ShopName='Sample Dealer 04 Motors (TEST)');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Suzuki','Cultus',2022,3300000,'Silver',1,'Used','Petrol',5,'Karachi',
  'TEST DATA - sample dealer 04 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 04 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d04,'Approved'
WHERE @d04 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d04 AND Make='Suzuki' AND Model='Cultus' AND `Year`=2022);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 52000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d04 AND v.Model='Cultus' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'suzuki-cultus.jpg','image/jpeg',{{SIZE:suzuki-cultus.jpg}},'cars/suzuki-cultus.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:suzuki-cultus.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d04 AND v.Model='Cultus' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/suzuki-cultus.jpg');
INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,@d04,7,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 30 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*(1-2.5/100)),2.5,1.0,v.BasePrice,'TEST Dealer04 Suzuki Cultus group deal'
FROM Vehicles v WHERE v.OwnerUserId=@d04 AND v.Model='Cultus' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Dealer04 Suzuki Cultus group deal' AND d.Status='Open');
INSERT INTO Quotes (DealerId, DealId, QuotedPrice, DiscountPercent, ValidUntil, DeliveryDays, Notes, Status)
SELECT @d04, d.DealId, ROUND(d.SnapshotBasePrice*0.975), 2.5,
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 14 DAY),'%Y-%m-%d'), 55,
  'TEST sample quote from Sample Dealer 04.', 'Pending'
FROM GroupDeals d
WHERE @d04 IS NOT NULL AND d.Status='Open'
  AND d.SnapshotCarName='TEST Toyota Corolla group deal'
  AND NOT EXISTS (SELECT 1 FROM Quotes q WHERE q.DealerId=@d04 AND q.DealId=d.DealId AND q.Status='Pending');
INSERT IGNORE INTO Negotiations (DealId, RoundNumber, Status, LastUpdated)
SELECT DealId, 1, 'In Progress', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM GroupDeals WHERE SnapshotCarName='TEST Dealer04 Suzuki Cultus group deal' AND Status='Open';

SET @d05 = (SELECT UserId FROM Users WHERE Email='dealer05@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d05 WHERE @d05 IS NOT NULL AND 05 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 05 Motors (TEST)', City='Lahore',
  IsVerified=1, Rating=4.0
WHERE DealerId=@d05;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate, ReviewNote)
SELECT @d05,'Sample Dealer 05 Motors (TEST)','TEST address','Lahore','+92 300 0000000',
  'TEST sample approved application.','Approved',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'TEST approved sample'
WHERE @d05 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d05 AND ShopName='Sample Dealer 05 Motors (TEST)');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Honda','City',2023,4300000,'White',1,'Used','Petrol',5,'Lahore',
  'TEST DATA - sample dealer 05 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 05 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d05,'Approved'
WHERE @d05 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d05 AND Make='Honda' AND Model='City' AND `Year`=2023);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 55000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d05 AND v.Model='City' AND v.`Year`=2023
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'honda-city.jpg','image/jpeg',{{SIZE:honda-city.jpg}},'cars/honda-city.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:honda-city.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d05 AND v.Model='City' AND v.`Year`=2023
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/honda-city.jpg');
INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,@d05,6,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 30 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*(1-2.0/100)),2.0,1.0,v.BasePrice,'TEST Dealer05 Honda City group deal'
FROM Vehicles v WHERE v.OwnerUserId=@d05 AND v.Model='City' AND v.`Year`=2023
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Dealer05 Honda City group deal' AND d.Status='Open');
INSERT INTO Quotes (DealerId, DealId, QuotedPrice, DiscountPercent, ValidUntil, DeliveryDays, Notes, Status)
SELECT @d05, d.DealId, ROUND(d.SnapshotBasePrice*0.975), 2.5,
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 14 DAY),'%Y-%m-%d'), 55,
  'TEST sample quote from Sample Dealer 05.', 'Pending'
FROM GroupDeals d
WHERE @d05 IS NOT NULL AND d.Status='Open'
  AND d.SnapshotCarName='TEST Toyota Corolla group deal'
  AND NOT EXISTS (SELECT 1 FROM Quotes q WHERE q.DealerId=@d05 AND q.DealId=d.DealId AND q.Status='Pending');
INSERT IGNORE INTO Negotiations (DealId, RoundNumber, Status, LastUpdated)
SELECT DealId, 1, 'In Progress', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM GroupDeals WHERE SnapshotCarName='TEST Dealer05 Honda City group deal' AND Status='Open';

SET @d06 = (SELECT UserId FROM Users WHERE Email='dealer06@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d06 WHERE @d06 IS NOT NULL AND 06 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 06 Motors (TEST)', City='Faisalabad',
  IsVerified=1, Rating=4.0
WHERE DealerId=@d06;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate, ReviewNote)
SELECT @d06,'Sample Dealer 06 Motors (TEST)','TEST address','Faisalabad','+92 300 0000000',
  'TEST sample approved application.','Approved',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'TEST approved sample'
WHERE @d06 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d06 AND ShopName='Sample Dealer 06 Motors (TEST)');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Toyota','Yaris',2022,4250000,'White',1,'Used','Petrol',5,'Faisalabad',
  'TEST DATA - sample dealer 06 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 06 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d06,'Approved'
WHERE @d06 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d06 AND Make='Toyota' AND Model='Yaris' AND `Year`=2022);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 58000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d06 AND v.Model='Yaris' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'toyota-yaris.jpg','image/jpeg',{{SIZE:toyota-yaris.jpg}},'cars/toyota-yaris.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:toyota-yaris.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d06 AND v.Model='Yaris' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/toyota-yaris.jpg');
INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,@d06,6,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 30 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*(1-2.0/100)),2.0,1.0,v.BasePrice,'TEST Dealer06 Toyota Yaris group deal'
FROM Vehicles v WHERE v.OwnerUserId=@d06 AND v.Model='Yaris' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Dealer06 Toyota Yaris group deal' AND d.Status='Open');
INSERT INTO Quotes (DealerId, DealId, QuotedPrice, DiscountPercent, ValidUntil, DeliveryDays, Notes, Status)
SELECT @d06, d.DealId, ROUND(d.SnapshotBasePrice*0.975), 2.5,
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 14 DAY),'%Y-%m-%d'), 55,
  'TEST sample quote from Sample Dealer 06.', 'Pending'
FROM GroupDeals d
WHERE @d06 IS NOT NULL AND d.Status='Open'
  AND d.SnapshotCarName='TEST Toyota Corolla group deal'
  AND NOT EXISTS (SELECT 1 FROM Quotes q WHERE q.DealerId=@d06 AND q.DealId=d.DealId AND q.Status='Pending');
INSERT IGNORE INTO Negotiations (DealId, RoundNumber, Status, LastUpdated)
SELECT DealId, 1, 'In Progress', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM GroupDeals WHERE SnapshotCarName='TEST Dealer06 Toyota Yaris group deal' AND Status='Open';

SET @d07 = (SELECT UserId FROM Users WHERE Email='dealer07@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d07 WHERE @d07 IS NOT NULL AND 07 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 07 Motors (TEST)', City='Lahore',
  IsVerified=1, Rating=4.0
WHERE DealerId=@d07;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate, ReviewNote)
SELECT @d07,'Sample Dealer 07 Motors (TEST)','TEST address','Lahore','+92 300 0000000',
  'TEST sample approved application.','Approved',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'TEST approved sample'
WHERE @d07 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d07 AND ShopName='Sample Dealer 07 Motors (TEST)');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Toyota','Corolla',2021,5300000,'White',1,'Used','Petrol',5,'Lahore',
  'TEST DATA - sample dealer 07 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 07 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d07,'Approved'
WHERE @d07 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d07 AND Make='Toyota' AND Model='Corolla' AND `Year`=2021);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 61000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d07 AND v.Model='Corolla' AND v.`Year`=2021
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'toyota-corolla.jpg','image/jpeg',{{SIZE:toyota-corolla.jpg}},'cars/toyota-corolla.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:toyota-corolla.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d07 AND v.Model='Corolla' AND v.`Year`=2021
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/toyota-corolla.jpg');
INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,@d07,5,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 30 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*(1-2.5/100)),2.5,1.0,v.BasePrice,'TEST Dealer07 Toyota Corolla group deal'
FROM Vehicles v WHERE v.OwnerUserId=@d07 AND v.Model='Corolla' AND v.`Year`=2021
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Dealer07 Toyota Corolla group deal' AND d.Status='Open');
INSERT INTO Quotes (DealerId, DealId, QuotedPrice, DiscountPercent, ValidUntil, DeliveryDays, Notes, Status)
SELECT @d07, d.DealId, ROUND(d.SnapshotBasePrice*0.975), 2.5,
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 14 DAY),'%Y-%m-%d'), 55,
  'TEST sample quote from Sample Dealer 07.', 'Pending'
FROM GroupDeals d
WHERE @d07 IS NOT NULL AND d.Status='Open'
  AND d.SnapshotCarName='TEST Toyota Corolla group deal'
  AND NOT EXISTS (SELECT 1 FROM Quotes q WHERE q.DealerId=@d07 AND q.DealId=d.DealId AND q.Status='Pending');
INSERT IGNORE INTO Negotiations (DealId, RoundNumber, Status, LastUpdated)
SELECT DealId, 1, 'In Progress', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM GroupDeals WHERE SnapshotCarName='TEST Dealer07 Toyota Corolla group deal' AND Status='Open';

SET @d08 = (SELECT UserId FROM Users WHERE Email='dealer08@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d08 WHERE @d08 IS NOT NULL AND 08 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 08 Motors (TEST)', City='Karachi',
  IsVerified=1, Rating=4.0
WHERE DealerId=@d08;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate, ReviewNote)
SELECT @d08,'Sample Dealer 08 Motors (TEST)','TEST address','Karachi','+92 300 0000000',
  'TEST sample approved application.','Approved',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'TEST approved sample'
WHERE @d08 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d08 AND ShopName='Sample Dealer 08 Motors (TEST)');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Honda','Civic',2022,6500000,'White',1,'Used','Petrol',5,'Karachi',
  'TEST DATA - sample dealer 08 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 08 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d08,'Approved'
WHERE @d08 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d08 AND Make='Honda' AND Model='Civic' AND `Year`=2022);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 64000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d08 AND v.Model='Civic' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'honda-civic.jpg','image/jpeg',{{SIZE:honda-civic.jpg}},'cars/honda-civic.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:honda-civic.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d08 AND v.Model='Civic' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/honda-civic.jpg');
INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,@d08,5,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 30 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*(1-2.0/100)),2.0,1.0,v.BasePrice,'TEST Dealer08 Honda Civic group deal'
FROM Vehicles v WHERE v.OwnerUserId=@d08 AND v.Model='Civic' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Dealer08 Honda Civic group deal' AND d.Status='Open');
INSERT INTO Quotes (DealerId, DealId, QuotedPrice, DiscountPercent, ValidUntil, DeliveryDays, Notes, Status)
SELECT @d08, d.DealId, ROUND(d.SnapshotBasePrice*0.975), 2.5,
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 14 DAY),'%Y-%m-%d'), 55,
  'TEST sample quote from Sample Dealer 08.', 'Pending'
FROM GroupDeals d
WHERE @d08 IS NOT NULL AND d.Status='Open'
  AND d.SnapshotCarName='TEST Toyota Corolla group deal'
  AND NOT EXISTS (SELECT 1 FROM Quotes q WHERE q.DealerId=@d08 AND q.DealId=d.DealId AND q.Status='Pending');
INSERT IGNORE INTO Negotiations (DealId, RoundNumber, Status, LastUpdated)
SELECT DealId, 1, 'In Progress', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM GroupDeals WHERE SnapshotCarName='TEST Dealer08 Honda Civic group deal' AND Status='Open';

SET @d09 = (SELECT UserId FROM Users WHERE Email='dealer09@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d09 WHERE @d09 IS NOT NULL AND 09 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 09 Motors (TEST)', City='Islamabad',
  IsVerified=1, Rating=4.0
WHERE DealerId=@d09;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate, ReviewNote)
SELECT @d09,'Sample Dealer 09 Motors (TEST)','TEST address','Islamabad','+92 300 0000000',
  'TEST sample approved application.','Approved',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'TEST approved sample'
WHERE @d09 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d09 AND ShopName='Sample Dealer 09 Motors (TEST)');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Kia','Sportage',2021,5900000,'White',1,'Used','Petrol',5,'Islamabad',
  'TEST DATA - sample dealer 09 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 09 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d09,'Approved'
WHERE @d09 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d09 AND Make='Kia' AND Model='Sportage' AND `Year`=2021);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 67000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d09 AND v.Model='Sportage' AND v.`Year`=2021
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'kia-sportage.jpg','image/jpeg',{{SIZE:kia-sportage.jpg}},'cars/kia-sportage.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:kia-sportage.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d09 AND v.Model='Sportage' AND v.`Year`=2021
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/kia-sportage.jpg');
INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,@d09,4,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 30 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*(1-2.0/100)),2.0,1.0,v.BasePrice,'TEST Dealer09 Kia Sportage group deal'
FROM Vehicles v WHERE v.OwnerUserId=@d09 AND v.Model='Sportage' AND v.`Year`=2021
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Dealer09 Kia Sportage group deal' AND d.Status='Open');
INSERT INTO Quotes (DealerId, DealId, QuotedPrice, DiscountPercent, ValidUntil, DeliveryDays, Notes, Status)
SELECT @d09, d.DealId, ROUND(d.SnapshotBasePrice*0.975), 2.5,
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 14 DAY),'%Y-%m-%d'), 55,
  'TEST sample quote from Sample Dealer 09.', 'Pending'
FROM GroupDeals d
WHERE @d09 IS NOT NULL AND d.Status='Open'
  AND d.SnapshotCarName='TEST Toyota Corolla group deal'
  AND NOT EXISTS (SELECT 1 FROM Quotes q WHERE q.DealerId=@d09 AND q.DealId=d.DealId AND q.Status='Pending');
INSERT IGNORE INTO Negotiations (DealId, RoundNumber, Status, LastUpdated)
SELECT DealId, 1, 'In Progress', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM GroupDeals WHERE SnapshotCarName='TEST Dealer09 Kia Sportage group deal' AND Status='Open';

SET @d10 = (SELECT UserId FROM Users WHERE Email='dealer10@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d10 WHERE @d10 IS NOT NULL AND 10 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 10 Motors (TEST)', City='Rawalpindi',
  IsVerified=1, Rating=4.0
WHERE DealerId=@d10;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate, ReviewNote)
SELECT @d10,'Sample Dealer 10 Motors (TEST)','TEST address','Rawalpindi','+92 300 0000000',
  'TEST sample approved application.','Approved',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'TEST approved sample'
WHERE @d10 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d10 AND ShopName='Sample Dealer 10 Motors (TEST)');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Hyundai','Tucson',2022,6100000,'Red',1,'Used','Petrol',5,'Rawalpindi',
  'TEST DATA - sample dealer 10 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 10 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d10,'Approved'
WHERE @d10 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d10 AND Make='Hyundai' AND Model='Tucson' AND `Year`=2022);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 70000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d10 AND v.Model='Tucson' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'hyundai-tucson.jpg','image/jpeg',{{SIZE:hyundai-tucson.jpg}},'cars/hyundai-tucson.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:hyundai-tucson.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d10 AND v.Model='Tucson' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/hyundai-tucson.jpg');
INSERT INTO GroupDeals (VehicleId, DealerId, TargetGroupSize, Status,
  CreatedDate, DeadlineDate, NegotiatedPrice, DiscountPercent,
  CommissionPercent, SnapshotBasePrice, SnapshotCarName)
SELECT v.VehicleId,@d10,4,'Open',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 30 DAY),'%Y-%m-%d'),
  ROUND(v.BasePrice*(1-2.0/100)),2.0,1.0,v.BasePrice,'TEST Dealer10 Hyundai Tucson group deal'
FROM Vehicles v WHERE v.OwnerUserId=@d10 AND v.Model='Tucson' AND v.`Year`=2022
  AND NOT EXISTS (SELECT 1 FROM GroupDeals d WHERE d.VehicleId=v.VehicleId
    AND d.SnapshotCarName='TEST Dealer10 Hyundai Tucson group deal' AND d.Status='Open');
INSERT INTO Quotes (DealerId, DealId, QuotedPrice, DiscountPercent, ValidUntil, DeliveryDays, Notes, Status)
SELECT @d10, d.DealId, ROUND(d.SnapshotBasePrice*0.975), 2.5,
  DATE_FORMAT(DATE_ADD(CURDATE(),INTERVAL 14 DAY),'%Y-%m-%d'), 55,
  'TEST sample quote from Sample Dealer 10.', 'Pending'
FROM GroupDeals d
WHERE @d10 IS NOT NULL AND d.Status='Open'
  AND d.SnapshotCarName='TEST Toyota Corolla group deal'
  AND NOT EXISTS (SELECT 1 FROM Quotes q WHERE q.DealerId=@d10 AND q.DealId=d.DealId AND q.Status='Pending');
INSERT IGNORE INTO Negotiations (DealId, RoundNumber, Status, LastUpdated)
SELECT DealId, 1, 'In Progress', DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
FROM GroupDeals WHERE SnapshotCarName='TEST Dealer10 Hyundai Tucson group deal' AND Status='Open';

SET @d11 = (SELECT UserId FROM Users WHERE Email='dealer11@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d11 WHERE @d11 IS NOT NULL AND 11 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 11 Motors (TEST)', City='Multan',
  IsVerified=0, Rating=4.0
WHERE DealerId=@d11;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate)
SELECT @d11,'Sample Dealer 11 Motors (TEST)','TEST address','Multan','+92 300 0000000',
  'TEST sample application waiting for Admin review.','Pending',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE @d11 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d11 AND ShopName='Sample Dealer 11 Motors (TEST)' AND Status='Pending');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Suzuki','Swift',2023,4000000,'Red',0,'Used','Petrol',5,'Multan',
  'TEST DATA - sample dealer 11 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 11 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d11,'Pending'
WHERE @d11 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d11 AND Make='Suzuki' AND Model='Swift' AND `Year`=2023);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 73000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d11 AND v.Model='Swift' AND v.`Year`=2023
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'suzuki-swift.jpg','image/jpeg',{{SIZE:suzuki-swift.jpg}},'cars/suzuki-swift.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:suzuki-swift.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d11 AND v.Model='Swift' AND v.`Year`=2023
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/suzuki-swift.jpg');

SET @d12 = (SELECT UserId FROM Users WHERE Email='dealer12@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d12 WHERE @d12 IS NOT NULL AND 12 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 12 Motors (TEST)', City='Islamabad',
  IsVerified=0, Rating=4.0
WHERE DealerId=@d12;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate)
SELECT @d12,'Sample Dealer 12 Motors (TEST)','TEST address','Islamabad','+92 300 0000000',
  'TEST sample application waiting for Admin review.','Pending',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE @d12 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d12 AND ShopName='Sample Dealer 12 Motors (TEST)' AND Status='Pending');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Suzuki','Wagon R',2021,2650000,'Red',0,'Used','Petrol',5,'Islamabad',
  'TEST DATA - sample dealer 12 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 12 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d12,'Pending'
WHERE @d12 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d12 AND Make='Suzuki' AND Model='Wagon R' AND `Year`=2021);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 76000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d12 AND v.Model='Wagon R' AND v.`Year`=2021
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'suzuki-wagon-r.jpg','image/jpeg',{{SIZE:suzuki-wagon-r.jpg}},'cars/suzuki-wagon-r.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:suzuki-wagon-r.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d12 AND v.Model='Wagon R' AND v.`Year`=2021
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/suzuki-wagon-r.jpg');

SET @d13 = (SELECT UserId FROM Users WHERE Email='dealer13@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d13 WHERE @d13 IS NOT NULL AND 13 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 13 Motors (TEST)', City='Peshawar',
  IsVerified=0, Rating=4.0
WHERE DealerId=@d13;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate)
SELECT @d13,'Sample Dealer 13 Motors (TEST)','TEST address','Peshawar','+92 300 0000000',
  'TEST sample application waiting for Admin review.','Pending',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z')
WHERE @d13 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d13 AND ShopName='Sample Dealer 13 Motors (TEST)' AND Status='Pending');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Suzuki','Mehran',2018,1150000,'Silver',0,'Used','Petrol',5,'Peshawar',
  'TEST DATA - sample dealer 13 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 13 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d13,'Pending'
WHERE @d13 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d13 AND Make='Suzuki' AND Model='Mehran' AND `Year`=2018);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 79000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d13 AND v.Model='Mehran' AND v.`Year`=2018
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'used-suzuki-mehran.jpg','image/jpeg',{{SIZE:used-suzuki-mehran.jpg}},'cars/used-suzuki-mehran.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:used-suzuki-mehran.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d13 AND v.Model='Mehran' AND v.`Year`=2018
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/used-suzuki-mehran.jpg');

SET @d14 = (SELECT UserId FROM Users WHERE Email='dealer14@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d14 WHERE @d14 IS NOT NULL AND 14 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 14 Motors (TEST)', City='Hyderabad',
  IsVerified=0, Rating=4.0
WHERE DealerId=@d14;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate, ReviewNote)
SELECT @d14,'Sample Dealer 14 Motors (TEST)','TEST address','Hyderabad','+92 300 0000000',
  'TEST sample rejected application.','Rejected',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'TEST rejected sample'
WHERE @d14 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d14 AND ShopName='Sample Dealer 14 Motors (TEST)');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Suzuki','Bolan',2019,1600000,'Blue',0,'Used','Petrol',5,'Hyderabad',
  'TEST DATA - sample dealer 14 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 14 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d14,'Rejected'
WHERE @d14 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d14 AND Make='Suzuki' AND Model='Bolan' AND `Year`=2019);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 82000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d14 AND v.Model='Bolan' AND v.`Year`=2019
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'used-suzuki-bolan.jpg','image/jpeg',{{SIZE:used-suzuki-bolan.jpg}},'cars/used-suzuki-bolan.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:used-suzuki-bolan.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d14 AND v.Model='Bolan' AND v.`Year`=2019
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/used-suzuki-bolan.jpg');

SET @d15 = (SELECT UserId FROM Users WHERE Email='dealer15@sample.autonexa.test');
INSERT IGNORE INTO Dealers (DealerId) SELECT @d15 WHERE @d15 IS NOT NULL AND 15 NOT IN (11,12,13,14);
UPDATE Dealers SET DealershipName='Sample Dealer 15 Motors (TEST)', City='Lahore',
  IsVerified=1, Rating=4.0
WHERE DealerId=@d15;
INSERT INTO DealerApplications (UserId, ShopName, Address, City, Phone, DocumentNote, Status, CreatedDate, ReviewNote)
SELECT @d15,'Sample Dealer 15 Motors (TEST)','TEST address','Lahore','+92 300 0000000',
  'TEST sample approved application.','Approved',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'TEST approved sample'
WHERE @d15 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM DealerApplications
  WHERE UserId=@d15 AND ShopName='Sample Dealer 15 Motors (TEST)');
INSERT INTO Vehicles (Make, Model, `Year`, BasePrice, Colour, IsAvailable,
  VehicleType, FuelType, Seats, City, PriceSource, PriceDate, Features,
  ConditionNotes, UpdatedDate, OwnerUserId, ApprovalStatus)
SELECT 'Toyota','Corolla',2020,4750000,'Grey',1,'Used','Petrol',5,'Lahore',
  'TEST DATA - sample dealer 15 car, Admin must verify',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%d'),
  'TEST sample dealer 15 listing. Automatic. Air conditioner.',
  'TEST listing only. Inspect before any real deal.',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),@d15,'Approved'
WHERE @d15 IS NOT NULL AND NOT EXISTS (SELECT 1 FROM Vehicles
  WHERE OwnerUserId=@d15 AND Make='Toyota' AND Model='Corolla' AND `Year`=2020);
INSERT INTO UsedCars (VehicleId, MileageKm, `Condition`, InspectionStatus, RegistrationNumber, ChassisNumber, NumberOfOwners)
SELECT v.VehicleId, 85000, 'TEST - good, inspection needed', 'Not inspected', NULL, NULL, 1
FROM Vehicles v WHERE v.OwnerUserId=@d15 AND v.Model='Corolla' AND v.`Year`=2020
  AND NOT EXISTS (SELECT 1 FROM UsedCars u WHERE u.VehicleId=v.VehicleId);
INSERT INTO CarImages (VehicleId, FileName, ContentType, SizeBytes, StoredPath, SortOrder, IsMain, UploadedDate, FileHash)
SELECT v.VehicleId,'used-toyota-corolla.jpg','image/jpeg',{{SIZE:used-toyota-corolla.jpg}},'cars/used-toyota-corolla.jpg',0,1,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),'{{HASH:used-toyota-corolla.jpg}}'
FROM Vehicles v WHERE v.OwnerUserId=@d15 AND v.Model='Corolla' AND v.`Year`=2020
  AND NOT EXISTS (SELECT 1 FROM CarImages c WHERE c.VehicleId=v.VehicleId AND c.StoredPath='cars/used-toyota-corolla.jpg');

-- Buyers 13-18 join dealer deals (varied honest states).
INSERT INTO Bookings (BuyerId, DealId, BookingDate, Status, DeliveryStage, UpdatedDate, TokenDeadline)
SELECT u.UserId, d.DealId,
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  m.Status, 'Booked',
  DATE_FORMAT(UTC_TIMESTAMP(),'%Y-%m-%dT%H:%i:%s.0000000Z'),
  CASE WHEN m.Status='TokenPending'
    THEN DATE_FORMAT(DATE_ADD(UTC_TIMESTAMP(),INTERVAL 48 HOUR),'%Y-%m-%dT%H:%i:%s.0000000Z')
    ELSE NULL END
FROM (
  SELECT 'buyer13@sample.autonexa.test' AS Email,'TEST Dealer03 Suzuki Alto group deal' AS Deal,'TokenPending' AS Status
  UNION ALL SELECT 'buyer14@sample.autonexa.test','TEST Dealer05 Honda City group deal','Confirmed'
  UNION ALL SELECT 'buyer15@sample.autonexa.test','TEST Dealer07 Toyota Corolla group deal','TokenPending'
  UNION ALL SELECT 'buyer16@sample.autonexa.test','TEST Dealer08 Honda Civic group deal','Confirmed'
  UNION ALL SELECT 'buyer17@sample.autonexa.test','TEST Dealer09 Kia Sportage group deal','TokenPending'
  UNION ALL SELECT 'buyer18@sample.autonexa.test','TEST Dealer10 Hyundai Tucson group deal','Cancelled'
) m
JOIN Users u ON u.Email=m.Email
JOIN GroupDeals d ON d.SnapshotCarName=m.Deal AND d.Status='Open'
WHERE NOT EXISTS (SELECT 1 FROM Bookings b WHERE b.BuyerId=u.UserId AND b.DealId=d.DealId);
INSERT INTO Tokens (BookingId, Amount, PaymentDate, Status)
SELECT b.BookingId, 25000, NULL,
  CASE WHEN b.Status='Cancelled' THEN 'Cancelled' ELSE 'TokenPending' END
FROM Bookings b JOIN Users u ON u.UserId=b.BuyerId
WHERE u.Email LIKE 'buyer%@sample.autonexa.test'
  AND NOT EXISTS (SELECT 1 FROM Tokens tk WHERE tk.BookingId=b.BookingId);
INSERT INTO Payments (BookingId, Amount, PaymentDate, Status, PaymentType, ReceivedBy)
SELECT b.BookingId, 25000, NULL, 'PendingVerification', 'Token', NULL
FROM Bookings b JOIN Users u ON u.UserId=b.BuyerId
WHERE u.Email LIKE 'buyer%@sample.autonexa.test' AND b.Status<>'Cancelled'
  AND NOT EXISTS (SELECT 1 FROM Payments p WHERE p.BookingId=b.BookingId AND p.PaymentType='Token');


-- Price refresh on re-run: existing sample dealer cars/deals follow
-- the PakWheels-average-below prices above (docs/PAKWHEELS-PRICE-CHECK.md).
UPDATE Vehicles v JOIN Users u ON u.UserId=v.OwnerUserId
SET v.BasePrice=CASE
  WHEN v.Model='Alto' AND v.`Year`=2023 THEN 2600000
  WHEN v.Model='Cultus' AND v.`Year`=2022 THEN 3300000
  WHEN v.Model='City' AND v.`Year`=2023 THEN 4300000
  WHEN v.Model='Yaris' AND v.`Year`=2022 THEN 4250000
  WHEN v.Model='Corolla' AND v.`Year`=2021 THEN 5300000
  WHEN v.Model='Civic' AND v.`Year`=2022 THEN 6500000
  WHEN v.Model='Sportage' AND v.`Year`=2021 THEN 5900000
  WHEN v.Model='Tucson' AND v.`Year`=2022 THEN 6100000
  WHEN v.Model='Swift' AND v.`Year`=2023 THEN 4000000
  WHEN v.Model='Wagon R' AND v.`Year`=2021 THEN 2650000
  WHEN v.Model='Mehran' AND v.`Year`=2018 THEN 1150000
  WHEN v.Model='Bolan' AND v.`Year`=2019 THEN 1600000
  WHEN v.Model='Corolla' AND v.`Year`=2020 THEN 4750000
  ELSE v.BasePrice END,
  v.PriceSource='TEST sample dealer price reduced 2027-01-01 - Admin must verify real price'
WHERE u.Email LIKE '%@sample.autonexa.test';
UPDATE GroupDeals d JOIN Vehicles v ON v.VehicleId=d.VehicleId
SET d.SnapshotBasePrice=v.BasePrice,
    d.NegotiatedPrice=ROUND(v.BasePrice*(1-d.DiscountPercent/100))
WHERE d.Status='Open' AND d.SnapshotCarName LIKE 'TEST %';


-- Basic specs for every sample car: variant, transmission, engine cc.
-- (Spec table is NewCars; cards/detail read cc/transmission from there.)
INSERT INTO NewCars (VehicleId, Variant, Transmission, EngineCapacityCc,
    GroupDiscountPercent, EstimatedDeliveryDays)
SELECT v.VehicleId,
  CASE v.Model WHEN 'Alto' THEN 'VXR AGS' WHEN 'Cultus' THEN 'VXL AGS'
    WHEN 'Wagon R' THEN 'VXL AGS' WHEN 'City' THEN '1.2 CVT'
    WHEN 'Yaris' THEN 'ATIV CVT 1.3' WHEN 'Corolla' THEN 'Altis 1.6 CVT'
    WHEN 'Civic' THEN 'Oriel 1.8 CVT' WHEN 'Sportage' THEN 'FWD'
    WHEN 'Tucson' THEN 'GLS Sport' WHEN 'Swift' THEN 'GL CVT'
    WHEN 'Mehran' THEN 'VX' WHEN 'Bolan' THEN 'VX' ELSE '' END,
  CASE WHEN v.Model IN ('Mehran','Bolan') THEN 'Manual' ELSE 'Automatic' END,
  CASE v.Model WHEN 'Alto' THEN 660 WHEN 'Cultus' THEN 998
    WHEN 'Wagon R' THEN 998 WHEN 'City' THEN 1199 WHEN 'Yaris' THEN 1329
    WHEN 'Corolla' THEN 1598 WHEN 'Civic' THEN 1799 WHEN 'Sportage' THEN 1999
    WHEN 'Tucson' THEN 1999 WHEN 'Swift' THEN 1197 WHEN 'Mehran' THEN 796
    WHEN 'Bolan' THEN 796 ELSE 0 END,
  CASE v.Model WHEN 'Alto' THEN 3.0 WHEN 'Cultus' THEN 2.5
    WHEN 'Wagon R' THEN 2.5 WHEN 'City' THEN 2.0 WHEN 'Yaris' THEN 2.0
    WHEN 'Corolla' THEN 2.5 WHEN 'Civic' THEN 2.0 WHEN 'Sportage' THEN 2.0
    WHEN 'Tucson' THEN 2.0 WHEN 'Swift' THEN 2.5 ELSE 2.5 END, 14
FROM Vehicles v
WHERE v.VehicleType='Used' AND (v.OwnerUserId IS NULL
  OR v.OwnerUserId IN (SELECT UserId FROM Users WHERE Email LIKE '%@sample.autonexa.test'))
ON DUPLICATE KEY UPDATE Variant=VALUES(Variant), Transmission=VALUES(Transmission),
  EngineCapacityCc=VALUES(EngineCapacityCc), GroupDiscountPercent=VALUES(GroupDiscountPercent);

COMMIT;

-- Verification: sample accounts and feature data.
SELECT Email, Role, IdentityStatus, IsActive, IsEmailVerified FROM Users
WHERE Email LIKE '%@sample.autonexa.test' ORDER BY Email;
SELECT
  (SELECT COUNT(*) FROM DealerApplications WHERE ShopName LIKE 'Sample%TEST%') AS SampleDealerApps,
  (SELECT COUNT(*) FROM Quotes q JOIN Users u ON u.UserId=q.DealerId
     WHERE u.Email LIKE '%@sample.autonexa.test' AND q.Status='Pending') AS PendingSampleQuotes,
  (SELECT COUNT(*) FROM Bookings b JOIN Users u ON u.UserId=b.BuyerId
     WHERE u.Email LIKE '%@sample.autonexa.test') AS SampleBookings,
  (SELECT COUNT(*) FROM Vehicles WHERE OwnerUserId=@dealerOk) AS SampleDealerCars;
'@

# Replace size/hash tokens with real values from the copied pictures.
$carsSql = $carsSqlTemplate
foreach ($name in $imageNames) {
    $copied = Join-Path $uploadDir $name
    $size = (Get-Item -LiteralPath $copied).Length
    $hash = (Get-FileHash -LiteralPath $copied -Algorithm SHA256).Hash.ToLowerInvariant()
    $carsSql = $carsSql.Replace("{{SIZE:$name}}", [string]$size)
    $carsSql = $carsSql.Replace("{{HASH:$name}}", $hash)
    $sampleSqlTemplate = $sampleSqlTemplate.Replace("{{SIZE:$name}}", [string]$size)
    $sampleSqlTemplate = $sampleSqlTemplate.Replace("{{HASH:$name}}", $hash)
}
if ($carsSql.Contains("{{SIZE:") -or $carsSql.Contains("{{HASH:") -or
    $sampleSqlTemplate.Contains("{{SIZE:") -or $sampleSqlTemplate.Contains("{{HASH:")) {
    throw "A picture size/hash token was not replaced. Nothing was sent to MySQL."
}
$buyerSql = $null
if (-not $SkipTestBuyer) {
    # Escape the buyer email for the SQL string literal.
    $escapedEmail = $buyerEmail.Replace('\', '\\').Replace("'", "''")
    $buyerSql = $buyerSqlTemplate.Replace("{{BUYER_EMAIL}}", $escapedEmail)
}
# Counts-only verification when the test buyer is skipped (the full
# verification tables live at the end of the test-buyer SQL).
$countsSql = @'
SET NAMES utf8mb4;
USE autonexa;
SELECT COUNT(*) AS Vehicles FROM Vehicles;
SELECT COUNT(*) AS TestCarImages FROM CarImages WHERE StoredPath LIKE 'cars/%';
SELECT COUNT(*) AS OpenTestGroupDeals FROM GroupDeals
WHERE Status='Open' AND SnapshotCarName LIKE 'TEST %';
SELECT SnapshotCarName, TargetGroupSize, DeadlineDate, SnapshotBasePrice,
  NegotiatedPrice, (SnapshotBasePrice-NegotiatedPrice) AS SavingPerCar
FROM GroupDeals
WHERE Status='Open' AND SnapshotCarName LIKE 'TEST %'
ORDER BY SavingPerCar DESC;
'@
$escapedDealerEmail = $DealerEmail.Replace('\', '\\').Replace("'", "''")
$sampleSqlTemplate = $sampleSqlTemplate.Replace("{{DEALER_EMAIL}}", $escapedDealerEmail)
# Final token audit: no template token may reach MySQL.
if ($carsSql.Contains("{{") -or $sampleSqlTemplate.Contains("{{") -or
    ($buyerSql -and $buyerSql.Contains("{{")) -or $countsSql.Contains("{{")) {
    throw "A setup token was not replaced. Nothing was sent to MySQL."
}

function Invoke-MySql([string]$sqlText, [string]$label) {
    $sqlFile = Join-Path ([System.IO.Path]::GetTempPath()) `
        ("autonexa-test-data-" + [System.Guid]::NewGuid().ToString("N") + ".sql")
    try {
        [System.IO.File]::WriteAllText($sqlFile, $sqlText,
            (New-Object System.Text.UTF8Encoding($false)))
        $env:MYSQL_PWD = $dbPassword
        Get-Content -Raw -LiteralPath $sqlFile | & $mysqlExe `
            -u autonexa_app --default-character-set=utf8mb4 -t
        if ($LASTEXITCODE -ne 0) {
            throw "MySQL stopped during $label (exit code $LASTEXITCODE). Check Password 2 and that MySQL80 is running."
        }
    }
    finally {
        Remove-Item Env:MYSQL_PWD -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $sqlFile -Force -ErrorAction SilentlyContinue
    }
}

try {
    # 1) Cars, pictures, deals.
    Invoke-MySql $carsSql "car test data"

    # 2) Test buyer account through the backend itself, so the
    #    password hash + pepper handling is exactly the app's own.
    $savedEnv = @{}
    foreach ($key in @("AUTONEXA_MYSQL_CONNECTION","AUTONEXA_UPLOAD_DIR",
            "AUTONEXA_DATA_DIR","AUTONEXA_TEST_BUYER_EMAIL",
            "AUTONEXA_TEST_BUYER_PASSWORD","AUTONEXA_TEST_BUYER_RESET_PASSWORD",
            "AUTONEXA_ADMIN_NAME","AUTONEXA_ADMIN_EMAIL","AUTONEXA_ADMIN_PHONE",
            "AUTONEXA_ADMIN_PASSWORD","AUTONEXA_SAMPLE_EMAIL",
            "AUTONEXA_SAMPLE_PASSWORD","AUTONEXA_SAMPLE_NAME",
            "AUTONEXA_SAMPLE_ROLE","AUTONEXA_SAMPLE_IDENTITY",
            "AUTONEXA_SAMPLE_ACTIVE","AUTONEXA_SAMPLE_EMAIL_VERIFIED")) {
        $savedEnv[$key] = [Environment]::GetEnvironmentVariable($key)
    }
    try {
        # Direct string (DbConnectionStringBuilder hides the password).
        $quotedDbPassword = '"' + $dbPassword.Replace('"', '""') + '"'
        $env:AUTONEXA_MYSQL_CONNECTION = "Server=127.0.0.1;Port=3306;Database=autonexa;User ID=autonexa_app;Password=$quotedDbPassword;AllowPublicKeyRetrieval=True"
        if (-not $env:AUTONEXA_UPLOAD_DIR) { $env:AUTONEXA_UPLOAD_DIR = $uploadRoot }
        # Pepper folder must match the backend default: parent of uploads.
        if (-not $env:AUTONEXA_DATA_DIR) {
            $env:AUTONEXA_DATA_DIR = Split-Path $uploadRoot -Parent
        }
        if (-not $SkipTestBuyer) {
            $env:AUTONEXA_TEST_BUYER_EMAIL = $buyerEmail
            $env:AUTONEXA_TEST_BUYER_PASSWORD = $buyerPassword
            $env:AUTONEXA_TEST_BUYER_RESET_PASSWORD = if ($ResetTestBuyerPassword) { "true" } else { "false" }
        }
        Push-Location $repoRoot
        try {
            if ($adminPassword) {
                $env:AUTONEXA_ADMIN_NAME = "Rafay"
                $env:AUTONEXA_ADMIN_EMAIL = $adminEmail
                $env:AUTONEXA_ADMIN_PHONE = $adminPhone
                $env:AUTONEXA_ADMIN_PASSWORD = $adminPassword
                dotnet run --project src\AutoNexaBackend -- create-admin
                if ($LASTEXITCODE -ne 0) {
                    throw "Admin creation failed. Read the message above."
                }
                Remove-Item Env:AUTONEXA_ADMIN_PASSWORD -ErrorAction SilentlyContinue
                $adminPassword = $null
            }
            if (-not $SkipTestBuyer) {
                dotnet run --project src\AutoNexaBackend -- create-test-buyer
                if ($LASTEXITCODE -ne 0) {
                    throw "Test buyer creation failed. Read the message above."
                }
            }
            # Sample dealers/users + 18 sample buyers. Passwords are
            # generated HERE on this computer, hashed into the DB by
            # the backend, printed once and saved to TEST-ACCOUNTS.txt
            # (gitignored). They are never in the repo.
            $sampleAccounts = @(
                @{ Email=$DealerEmail; Name="Sample Dealer Approved"; Role="Dealer"; Identity="Verified"; Active="true"; EmailVerified="true" },
                @{ Email="dealer.pending@sample.autonexa.test"; Name="Sample Dealer Pending"; Role="Buyer"; Identity="Pending"; Active="true"; EmailVerified="true" },
                @{ Email="buyer.verified@sample.autonexa.test"; Name="Sample Buyer Verified"; Role="Buyer"; Identity="Verified"; Active="true"; EmailVerified="true" },
                @{ Email="buyer.pending@sample.autonexa.test"; Name="Sample Buyer Pending"; Role="Buyer"; Identity="Pending"; Active="true"; EmailVerified="true" },
                @{ Email="buyer.inactive@sample.autonexa.test"; Name="Sample Buyer Inactive"; Role="Buyer"; Identity="Verified"; Active="false"; EmailVerified="true" },
                @{ Email="buyer.new@sample.autonexa.test"; Name="Sample Buyer New"; Role="Buyer"; Identity="NotSubmitted"; Active="true"; EmailVerified="false" }
            )
            for ($i = 1; $i -le 18; $i++) {
                $nn = "{0:D2}" -f $i
                $sampleAccounts += @{
                    Email = "buyer$nn@sample.autonexa.test"
                    Name = "Sample Buyer $nn"; Role = "Buyer"
                    Identity = if ($i -in 5,13) { "Pending" } else { "Verified" }
                    Active = "true"; EmailVerified = "true"
                }
            }
            # 13 more dealers (15 dealer accounts in total with the
            # two named ones above): approved, pending approval,
            # rejected application, inactive.
            for ($i = 3; $i -le 15; $i++) {
                $nn = "{0:D2}" -f $i
                $sampleAccounts += @{
                    Email = "dealer$nn@sample.autonexa.test"
                    Name = "Sample Dealer $nn"
                    Role = if ($i -le 10 -or $i -eq 15) { "Dealer" } else { "Buyer" }
                    Identity = if ($i -in 11,12,13) { "Pending" } else { "Verified" }
                    Active = if ($i -eq 15) { "false" } else { "true" }
                    EmailVerified = "true"
                }
            }
            $credentialLines = @(
                "AutoNexa SAMPLE test accounts - generated on this computer only.",
                "Never commit or share this file. Passwords are hashed in the database.",
                "Login OTP for sample accounts: start backend with AUTONEXA_LOCAL_TEST_OTP=true",
                "and read the OTP from the backend console (local test only).",
                "",
                "Admin: $adminEmail (password you typed at setup, not saved here)"
            )
            if (-not $SkipTestBuyer) {
                $credentialLines += "Test buyer (your email): $buyerEmail (password you typed at setup, not saved here)"
            }
            $credentialLines += ""
            foreach ($account in $sampleAccounts) {
                $samplePassword = New-SamplePassword
                $env:AUTONEXA_SAMPLE_EMAIL = $account.Email
                $env:AUTONEXA_SAMPLE_PASSWORD = $samplePassword
                $env:AUTONEXA_SAMPLE_NAME = $account.Name
                $env:AUTONEXA_SAMPLE_ROLE = $account.Role
                $env:AUTONEXA_SAMPLE_IDENTITY = $account.Identity
                $env:AUTONEXA_SAMPLE_ACTIVE = $account.Active
                $env:AUTONEXA_SAMPLE_EMAIL_VERIFIED = $account.EmailVerified
                dotnet run --project src\AutoNexaBackend -- create-sample-account
                if ($LASTEXITCODE -ne 0) {
                    throw "Sample account creation failed for $($account.Email). Read the message above."
                }
                $credentialLines += "$($account.Email)  |  $($account.Role)  |  identity $($account.Identity)  |  password: $samplePassword"
                $samplePassword = $null
            }
            Remove-Item Env:AUTONEXA_SAMPLE_PASSWORD -ErrorAction SilentlyContinue
            $accountsFile = Join-Path $repoRoot "TEST-ACCOUNTS.txt"
            [System.IO.File]::WriteAllLines($accountsFile, $credentialLines)
            Write-Host ""
            Write-Host "Sample account emails + passwords (also saved to TEST-ACCOUNTS.txt):"
            $credentialLines | ForEach-Object { Write-Host $_ }
        }
        finally { Pop-Location }
    }
    finally {
        foreach ($key in $savedEnv.Keys) {
            [Environment]::SetEnvironmentVariable($key, $savedEnv[$key])
        }
    }

    # 3) Sample buyer data (wishlist, booking, ticket, notifications),
    #    or counts only when the test buyer was skipped.
    if (-not $SkipTestBuyer) {
        Invoke-MySql $buyerSql "test buyer sample data"
    } else {
        Invoke-MySql $countsSql "test data counts"
    }

    # 4) Sample dealers/users, dealer cars/quotes, 18 sample buyers
    #    spread across deals in varied honest booking states.
    Invoke-MySql $sampleSqlTemplate "sample dealers and buyers data"
}
finally {
    $dbPassword = $null
    $buyerPassword = $null
}

Write-Host ""
Write-Host "Done. Expected: Vehicles 28, TestCarImages 28, OpenTestGroupDeals 15,"
if (-not $SkipTestBuyer) {
    Write-Host "FavouriteCars 2, WishlistDeals 2, SavedSearches 1, PendingBookings 1,"
} else {
    Write-Host "Test buyer skipped: no test-buyer favourites/wishlist/booking/ticket data."
}
Write-Host "37 sample accounts listed above (18 buyers + 15 dealers + named), dealer deals included."
Write-Host "Start the backend with AUTONEXA_LOCAL_TEST_OTP=true for sample logins"
Write-Host "(OTP prints in backend console), then follow docs\FEATURE-CHECK-GUIDE.md."
