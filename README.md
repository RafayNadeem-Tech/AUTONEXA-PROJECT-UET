# AutoNexa Android App v4 Design A/B + MySQL (clean zip)

AutoNexa is a **Group Car Buying System**: buyers join a group deal for a car,
reserve a seat with a refundable token, upload payment proof, and Admin verifies
the proof before any receipt is issued.

- Android app: .NET MAUI, `net11.0-android`, minimum Android API 24.
- Backend: **C#/.NET (ASP.NET Core `net11.0`) + MySQL 8.0** (MySqlConnector).
  This is the required stack: show the MySQL database to the database teacher
  (Workbench) and the C# code to the OOP teacher, connected together.
- Design A White Golden = Light theme, main/default. Design B Dark Luxury =
  Dark theme, extra option. No System option. See MOBILE-DESIGN.md.
- Login shows the Golden Apex logo only. Password eye is a real image icon.
- Admin: **terminal/server only**. No Create Admin screen, no public endpoint.
- Phone connection, two Debug ways: **Wi-Fi (no cable)** to the laptop LAN IP,
  or USB cable + `adb reverse` to localhost. MySQL stays on the laptop
  (`localhost:3306`, backend only) — the phone never connects to MySQL and
  port 3306 is never opened on Wi-Fi. Release builds use HTTPS only.

> Honest status: security/performance fixes are in code (docs/SECURITY_FIXES.md).
> Public launch still needs HTTPS hosting/domain, real SMTP App Password, legal
> review, trademark search, and Rafay verification on his laptop/phone.
> Publishing means a signed Release APK shared directly (not Google Play).
> Firebase push, payment gateway, SMS and NADRA verification are **not live**
> from code alone. Old embedded-database users/data do **not** move into MySQL
> automatically: create the Admin again from the terminal (step 3).

For a disposable test account, sample car photos and open groups, see the [local showroom walkthrough](demo/README.md).

## What you need on the laptop

- .NET 11 SDK on PATH, MAUI Android workload, JDK 21 and Android SDK. Set ANDROID_HOME to the SDK folder.
- Extract the source to a short path and open PowerShell in the folder containing AutoNexaAndroid.sln.
- MySQL Server 8.0 + Workbench (service `MySQL80` running).
- Android phone (USB debugging for install; Wi-Fi for no-wire use after).
- Project Gmail `autonexa.official.pk@gmail.com` with a Gmail App Password.
  Never put any password in code, zip, Git, screenshots or chat.

## 1. Create the MySQL database (Workbench, once)

1. Open MySQL Workbench, connect as root (password typed on laptop only).
2. File > Open SQL Script > `.\database\autonexa_mysql_schema.sql`
   > Execute. This creates database `autonexa`, 32 tables (16 proposal +
   16 extra app tables) and 9 sample seed cars. Safe to run again.
3. Create the app user: in the schema file, uncomment the 3 `autonexa_app`
   lines, replace the placeholder with your own strong password, execute
   only those lines, then delete the password from the editor tab.
   The backend must not run as root in normal use.
4. Verify in Workbench (also `database\autonexa_demo_queries.sql`):

```sql
SELECT VERSION();  -- 8.0.46 on Rafay laptop
SHOW DATABASES;    -- autonexa must be listed
USE autonexa;
SHOW TABLES;       -- 32 tables
SELECT COUNT(*) FROM Vehicles;  -- 9 seed cars
SELECT COUNT(*) FROM Users;     -- 0 until step 3
```

Full `mysql.exe` path (it is not in PATH):
`C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe`

## 2. Set backend environment variables (ONE PowerShell window)

Open PowerShell in `.`. Use the SAME window for
Admin creation and backend run. Variables die when the window closes.
Passwords are typed/pasted at prompts on the laptop only — never screenshot.

```powershell
$env:AUTONEXA_UPLOAD_DIR = "$PWD\uploads"
$env:AUTONEXA_URLS = "http://0.0.0.0:5080"
function Read-AutoNexaSecret([string]$Prompt) {
    $secure = Read-Host $Prompt -AsSecureString
    return [pscredential]::new("AutoNexa",$secure).GetNetworkCredential().Password
}
$mysqlPassword = Read-AutoNexaSecret "Type the autonexa_app MySQL password"
$env:AUTONEXA_MYSQL_CONNECTION = "Server=127.0.0.1;Port=3306;Database=autonexa;User ID=autonexa_app;Password=$mysqlPassword;AllowPublicKeyRetrieval=True"
Remove-Variable mysqlPassword
$env:AUTONEXA_SMTP_HOST = "smtp.gmail.com"
$env:AUTONEXA_SMTP_PORT = "465"  # Direct TLS. Port 587 uses STARTTLS.
$env:AUTONEXA_SMTP_USER = "autonexa.official.pk@gmail.com"
$env:AUTONEXA_SMTP_FROM = "autonexa.official.pk@gmail.com"
$env:AUTONEXA_SMTP_SSL = "true"
$env:AUTONEXA_SMTP_PASSWORD = Read-AutoNexaSecret "Paste the 16-letter Gmail App Password (no spaces)"
Write-Host "App Password length:" $env:AUTONEXA_SMTP_PASSWORD.Length
```

To test the configured mail connection without sending an OTP or accessing MySQL, run
`dotnet run --project .\src\AutoNexaBackend -- check-smtp` in the same PowerShell window.
An SMTP login success confirms server authentication only. Verify delivery separately in the recipient inbox.

`AUTONEXA_MYSQL_CONNECTION` is the ONLY MySQL connection secret variable.
`AllowPublicKeyRetrieval=True` is for this localhost laptop login only;
never use it for a public server. App Password length MUST be 16
(2-Step Verification ON for the Gmail). If not 16, OTP will fail.
Local pepper: a secret file is created beside `uploads` on first run;
never delete/change it (breaks OTP/CNIC hashes + encrypted bank details).
Production must set `AUTONEXA_HASH_PEPPER` (32+ chars), same forever.

## 3. Create the only Admin from terminal (same window, once)

Buyers never see Admin creation. Real phone number. Strong password:
10+ characters, upper, lower, digit, symbol, not your name/email name.
Write it in your diary. This creates the Admin row in MySQL `Users`.

```powershell
$env:AUTONEXA_ADMIN_NAME = "Rafay"
$env:AUTONEXA_ADMIN_EMAIL = "autonexa.official.pk@gmail.com"
$env:AUTONEXA_ADMIN_PHONE = "+92 3XX XXXXXXX"
$env:AUTONEXA_ADMIN_PASSWORD = Read-Host "Type the strong Admin password"
dotnet run --project src\AutoNexaBackend -- create-admin
Remove-Item Env:AUTONEXA_ADMIN_PASSWORD
```

Replace `+92 3XX XXXXXXX` with your real number. Only one Admin allowed
(database guard key enforces it). Reset / unlock from terminal only:

```powershell
$env:AUTONEXA_ADMIN_EMAIL = "autonexa.official.pk@gmail.com"
$env:AUTONEXA_ADMIN_NEW_PASSWORD = Read-Host "Type the NEW strong Admin password"
dotnet run --project src\AutoNexaBackend -- reset-admin-password
Remove-Item Env:AUTONEXA_ADMIN_NEW_PASSWORD
# lockout rescue: dotnet run --project src\AutoNexaBackend -- unlock-account
```

**Login 400 diagnosis:** stop repeated login tries (5 fails = 15-min lock).
In Workbench run the diagnosis query in `database\autonexa_demo_queries.sql`
(exact email, Role, IsEmailVerified, IsActive, FailedLoginCount,
LockoutUntil). 0 rows = that email is not in THIS MySQL database yet
(old database users did not move) — create Admin (above) or sign up again.
Wrong Role/inactive/locked shows in the same row. Then unlock/reset above.

## 4. Run backend (same window, keep it open)

```powershell
Get-NetTCPConnection -LocalPort 5080 -State Listen -ErrorAction SilentlyContinue |
  Select-Object -ExpandProperty OwningProcess -Unique |
  ForEach-Object { Stop-Process -Id $_ -Force }
dotnet run --project src\AutoNexaBackend
```

Startup must say `Database: MySQL autonexa on 127.0.0.1:3306`, Admin exists,
Email OTP SMTP configured. Health: `http://localhost:5080/api/health`
returns only `{"status":"OK"}`. OTP failure line: `[Email] OTP send failed:`.
Or run `powershell -ExecutionPolicy Bypass -File .\1-START-BACKEND.ps1`.

## 5A. Wi-Fi, no wire (preferred demo)

1. Phone and laptop on the **same Wi-Fi**. Backend running (step 4,
   `AUTONEXA_URLS=http://0.0.0.0:5080`).
2. Laptop IPv4: `ipconfig` > Wi-Fi adapter > IPv4 Address, e.g. `192.168.1.10`.
   This IP can change when the router restarts — update the app setting then.
3. Windows Firewall (once): allow inbound **TCP 5080, Private profile only**.
   Never create a rule for 3306; MySQL stays localhost-only.

```powershell
New-NetFirewallRule -DisplayName "AutoNexa Backend 5080 (Private)" -Direction Inbound -Protocol TCP -LocalPort 5080 -Action Allow -Profile Private
```

4. Phone browser first: open `http://192.168.1.10:5080/api/health`
   (your real IP). Must show `{"status":"OK"}` before login. If not:
   same Wi-Fi? backend window open? firewall rule? wrong IP?
5. App Login screen > **Server (Wi-Fi demo)** > type the laptop IP >
   **Save + Test Server**. Must say Connected. Then login + OTP.
   The IP is saved on the phone. Only private LAN IPs are accepted.

## 5B. USB connection

Enable USB debugging and authorize the laptop. Run `.\2-CONNECT-PHONE.ps1` after reconnecting the cable, then select USB on the login screen.

For the isolated MySQL demo, run `.-CONNECT-PHONE.ps1 -BackendPort 5091 -Watch` in a second PowerShell window. It reconnects the same authorized phone after a USB interruption and stops if you select another server. For the normal backend use port 5080. Use port 5092 only when a separate local backend is running there. Stop the watcher with Ctrl+C before shutting down the demo.

## 6. Debug build and installation

Run `dotnet build AutoNexaAndroid.sln` to build both projects. To build, install, forward port 5080 and open the app on one authorized device, run `.\3-BUILD-INSTALL-APP.ps1`. If you already have the signed Debug APK, install it directly and use step 5A or 5B.

For routine server startup after database setup, run `.\1-START-BACKEND.ps1`. It accepts existing environment settings and prompts for missing credentials. When moving an existing database, keep its original pepper and uploads. Point AUTONEXA_DATA_DIR at the original folder containing .autonexa-pepper or use the original AUTONEXA_HASH_PEPPER environment secret.

## Money rule (important)

- Join deal = seat reserved, token **TokenPending**. No money marked paid.
- Buyer uploads bank proof. Admin verifies only if money reached the bank.
- Receipt only after proof verification; token becomes Held.
- Pay order PendingVerification until proof verified.
- Refund: Requested > Approved > Paid. Mark Paid only after bank transfer.

## Production HTTPS

Release must not use localhost/LAN IP: in `Services\ApiSettings.cs` replace
the Release placeholder `https://your-autonexa-domain.example` with the real
HTTPS domain. Release cleartext is off and the server setting is hidden.
Backend production: MySQL on a private host (never public 3306),
`AUTONEXA_MYSQL_CONNECTION` + `AUTONEXA_HASH_PEPPER` + SMTP secrets in the
host secret store, uploads outside web root, HTTPS reverse proxy as only
public ingress, `AUTONEXA_ENVIRONMENT=Production`, `AllowedHosts` = real
domain, trusted-proxy list exact. Production refuses unsafe config.
See docs/BACKEND_DEPLOYMENT.md and docs/SECURITY_FIXES.md.

## Device checks

Switch from Light to Dark and back. Check the login emblem, deal cards and profile. With the backend connected, verify a buyer login, resend after the 60-second cooldown, and check that cars and group prices match the database.

## Project folders

- `src\AutoNexaAndroid` - MAUI Android app (Design A Light / B Dark).
- `src\AutoNexaBackend` - C#/.NET ASP.NET Core API + MySQL (DatabaseHelper).
- `database` - MySQL schema + teacher demo queries.
- `brand` - Golden Apex logo kit. `docs` - deployment/publish/store.

## Not live until Rafay connects/verifies

HTTPS hosting/domain, Gmail App Password, legal/trademark checks,
Firebase push, payment gateway, SMS, NADRA CNIC verification, dealer
contracts, real car prices/pictures, public support email/website,
and phone proof of this MySQL + Wi-Fi build on an Android phone.
