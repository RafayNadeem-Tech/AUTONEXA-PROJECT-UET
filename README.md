# AutoNexa Android App v4 Design A/B + MySQL (clean zip)

AutoNexa is a **used-car Group Buying System**: buyers join a group deal
for a good-condition used car, reserve a seat with a token, and Admin
confirms the join directly. A new car has a fixed company price, so a
big discount is difficult. In the used-car market, AutoNexa can bargain
with good dealers and try to get a better price for the group.
Basic idea: good-condition used cars at a good price below market average
(see docs/PAKWHEELS-PRICE-CHECK.md). Every car card shows year, variant,
engine cc, transmission and fuel; detail also shows city, mileage and condition.
Inspection of the used car and its documents is important before buying.
Payment-proof upload is temporarily removed: token stays pending and
no money is marked paid until a payment method is added back.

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

For a disposable test account, sample car photos and open groups, see the [local sample walkthrough](demo/README.md).

## What you need on the laptop

- .NET 11 SDK on PATH, MAUI Android workload, JDK 21 and Android SDK. Set ANDROID_HOME to the SDK folder.
- Extract the source to a short path and open PowerShell in the folder containing AutoNexaAndroid.sln.
- MySQL Server 8.0 + Workbench (service `MySQL80` running).
- Android phone (USB debugging for install; Wi-Fi for no-wire use after).
- Project Gmail `autonexa.official.pk@gmail.com` with a Gmail App Password.
  Never put any password in code, zip, Git, screenshots or chat.

## 0. Clone and check the computer (first)

Use **PowerShell** (prompt starts with `PS`), not Command Prompt.
In Command Prompt, type `powershell` and press Enter to switch.
Clone to a short path on a drive with free space:

```powershell
git clone https://github.com/RafayNadeem-Tech/AUTONEXA-PROJECT-UET.git E:\AutoNexa_Updated
cd E:\AutoNexa_Updated
Set-ExecutionPolicy -Scope Process Bypass -Force
.\0-CHECK-SETUP.ps1
```

`git` not recognized = Git is not installed or not in PATH.
Install Git for Windows, choose "Git from the command line and also
from 3rd-party software", reopen PowerShell, retry. The check
script needs no passwords. Fix every `[MISSING]` line first.
ZIP instead of clone: extract into the **parent** folder, never
into a folder with the same name (that makes a double folder and
script paths stop existing). Then `cd` to the folder containing
`AutoNexaAndroid.sln`.

Four passwords - do not mix them:

- **Password 1:** MySQL root password. Workbench/schema only.
- **Password 2:** `autonexa_app` project-database password.
  Backend and setup scripts ask for this.
- **Password 3:** 16-letter Gmail App Password. OTP email only.
- **Password 4:** Admin login password. App login only.

## 1. Create the MySQL database (Workbench, once)

1. Open MySQL Workbench, connect as root (password typed on laptop only).
2. File > Open SQL Script > `.\database\autonexa_mysql_schema.sql`
   > Execute. This creates database `autonexa`, 32 tables (16 proposal +
   16 extra app tables) and 9 sample seed cars. Safe to run again.
3. Create the app user `autonexa_app` with **Password 2** you choose
   (16+ characters, letters, numbers, symbol; no semicolon, quotes
   or spaces; write it in your diary). In Workbench:
   Server > Users and Privileges > Add Account > Login Name
   `autonexa_app`, Host `localhost`, type Password 2 twice, then
   Schema Privileges > Add Entry > `autonexa` > Select ALL > Apply.
   Never execute a placeholder password. The backend must not run
   as root in normal use. MySQL80 service must be Running
   (services.msc); root login uses **Password 1**.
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
$mysqlPassword = Read-AutoNexaSecret "PASSWORD 2 - Type the autonexa_app project-database password"
$env:AUTONEXA_MYSQL_CONNECTION = "Server=127.0.0.1;Port=3306;Database=autonexa;User ID=autonexa_app;Password=$mysqlPassword;AllowPublicKeyRetrieval=True"
Remove-Variable mysqlPassword
$env:AUTONEXA_SMTP_HOST = "smtp.gmail.com"
$env:AUTONEXA_SMTP_PORT = "465"  # Direct TLS. Port 587 uses STARTTLS.
$env:AUTONEXA_SMTP_USER = "autonexa.official.pk@gmail.com"
$env:AUTONEXA_SMTP_FROM = "autonexa.official.pk@gmail.com"
$env:AUTONEXA_SMTP_SSL = "true"
$env:AUTONEXA_SMTP_PASSWORD = Read-AutoNexaSecret "PASSWORD 3 - Paste the 16-letter Gmail App Password (no spaces)"
Write-Host "App Password length:" $env:AUTONEXA_SMTP_PASSWORD.Length
```

To test the configured mail connection without sending an OTP or accessing MySQL, run
`dotnet run --project .\src\AutoNexaBackend -- check-smtp` in the same PowerShell window.
Port 465 (direct TLS) is tried first; if the connection drops with an
`IOException` (network, firewall or antivirus blocking the port), port 587
(STARTTLS) is tried automatically and the working port is printed.
`1-START-BACKEND.ps1` reads that result and runs the backend on the working
port. A wrong App Password is different: Gmail rejects it with an
authentication error and no fallback hides it.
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
$env:AUTONEXA_ADMIN_PASSWORD = Read-AutoNexaSecret "PASSWORD 4 - Type the strong Admin login password"
dotnet run --project src\AutoNexaBackend -- create-admin
Remove-Item Env:AUTONEXA_ADMIN_PASSWORD
```

Replace `+92 3XX XXXXXXX` with your real number. Only one Admin allowed
(database guard key enforces it). Reset / unlock from terminal only:

```powershell
$env:AUTONEXA_ADMIN_EMAIL = "autonexa.official.pk@gmail.com"
$env:AUTONEXA_ADMIN_NEW_PASSWORD = Read-AutoNexaSecret "PASSWORD 4 - Type the NEW strong Admin login password"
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
Or simply run `.\1-START-BACKEND.ps1` (see below) - Gmail SMTP settings are preset in that script; you only type Password 2 and Password 3.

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

For the isolated MySQL demo, run `.\2-CONNECT-PHONE.ps1 -BackendPort 5091 -Watch` in a second PowerShell window. It reconnects the same authorized phone after a USB interruption and stops if you select another server. For the normal backend use port 5080. Use port 5092 only when a separate local backend is running there. Stop the watcher with Ctrl+C before shutting down the demo.

## 6. Debug build and installation

Run `dotnet build AutoNexaAndroid.sln` to build both projects. To build, install, forward port 5080 and open the app on one authorized device, run `.\3-BUILD-INSTALL-APP.ps1`. If you already have the signed Debug APK, install it directly and use step 5A or 5B.

For routine server startup after database setup, run `.\1-START-BACKEND.ps1`. Gmail SMTP host/port/user/from/SSL are preset in the script (not secrets); you only type **Password 2** (`autonexa_app` database password) and **Password 3** (16-letter Gmail App Password), hidden, never saved. The script sets Gmail settings fresh and asks Password 2 and Password 3 every run, then checks Gmail SMTP login before starting; an old wrong password in the window is never reused silently. When moving an existing database, keep its original pepper and uploads. Point AUTONEXA_DATA_DIR at the original folder containing .autonexa-pepper or use the original AUTONEXA_HASH_PEPPER environment secret.

## Test data, Admin and sample accounts (check every feature after cloning)

Fresh clone flow: **clone -> create schema + `autonexa_app` user ->
`.\5-SETUP-TEST-DATA.ps1` (passwords are prompted there and hashed
into the database by the backend) -> `.\1-START-BACKEND.ps1` ->
type Password 2 + Password 3 -> system ready -> login.**
Gmail SMTP settings are preset in `1-START-BACKEND.ps1`.
Passwords are never in this repo or in seed files.

From the repo root:

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force
.\5-SETUP-TEST-DATA.ps1
```

The script asks for Password 2 (the `autonexa_app` database
password). If no Admin exists yet, it creates the single Admin
**autonexa.official.pk@gmail.com** and asks you to choose the Admin
password (Password 4) at that moment. It then asks for a test buyer
email (your real email) and a strong password you choose. Then it:

- copies 13 real car pictures (`database\test-data\images`, Wikimedia
  Commons, licences in `database\test-data\CREDITS.md`) into
  `uploads\cars`;
- seeds 28 TEST used cars (10 catalogue used cars including Swift,
  3 older used cars, 15 sample dealer used cars) with year, mileage,
  condition and main pictures, plus 15 open TEST group deals
  (7 catalogue + 8 dealer deals). Saving is bargained price versus
  the used-car asking price;
- creates ONE pre-verified test Buyer with your email through the
  backend (fictional name/phone, sample identity Verified so Join
  Deal can be checked; no CNIC stored, NADRA not claimed live) -
  login needs your chosen password + OTP emailed to your email;
- creates 37 sample accounts with fictional
  `@sample.autonexa.test` emails: **15 dealers** (approved with own
  cars and group deals, pending approval, rejected, inactive;
  main dealer email changeable with `-DealerEmail`) and **18
  sample buyers (buyer01-buyer18) spread across catalogue and
  dealer deals**, plus named verified / pending-identity /
  inactive / new buyers, in varied states (waiting Admin confirm,
  confirmed, cancelled).
  Their passwords are generated on your computer during setup,
  hashed into the database, printed once and saved to
  `TEST-ACCOUNTS.txt` (gitignored - never commit or share it);
- adds sample data: dealer applications, dealer quotes, bookings,
  wishlist/favourites, saved search, support tickets, notifications
  and TEST inspection reports. No money is marked paid anywhere.

Sample accounts cannot receive email, so for local testing start
the backend with `AUTONEXA_LOCAL_TEST_OTP=true`: the OTP for a
sample account prints in the **backend console** (never in the
app). This flag is refused in Production and must stay off for
real use. Real accounts always get OTP by email.

Safe to run twice: no duplicates; sample passwords are regenerated
and `TEST-ACCOUNTS.txt` is rewritten. Forgot the test buyer
password? Re-run with `.\5-SETUP-TEST-DATA.ps1 -ResetTestBuyerPassword`.
Already have your own buyer account? Run `.\5-SETUP-TEST-DATA.ps1 -SkipTestBuyer` to skip the test buyer (Admin, sample buyers/dealers, cars and deals still created)
and type `RESET`. All prices are TEST sample asking prices set below the PakWheels average checked 2027-01-01 (see docs/PAKWHEELS-PRICE-CHECK.md),
not live market prices - Admin must verify condition and a real
price before a real deal, and no real money is used in testing.
Then start the backend with `.\1-START-BACKEND.ps1` and type only
Password 2 (`autonexa_app`) and Password 3 (16-letter Gmail App
Password) when asked. Build/install the app, login, and follow
[docs/FEATURE-CHECK-GUIDE.md](docs/FEATURE-CHECK-GUIDE.md).

Admin screens: **Users & Identity** has Pending Review / Verified
People / All Users lists - verified people are segregated and the
Verify button disappears for them (verify is idempotent on the
server too). **Joins & Money** lists TokenPending joins with
Confirm Join / Cancel Booking.

## Money rule (important)

- Join deal = seat reserved, token **TokenPending**. No money marked paid.
- Payment-proof upload is temporarily removed. Admin confirms the
  join directly (Joins & Money > Confirm Join); booking becomes
  Confirmed but token stays TokenPending, no receipt is issued.
  To restore proof upload later: re-enable the two upload endpoints
  in FeatureEndpoints/V4Endpoints and the Upload Proof button in
  MyBookingsPage; PaymentProofs table/history is untouched.
- Pay order stays PendingVerification until Admin confirms offline.
- Refund: Requested > Approved > Paid. Mark Paid only after bank transfer.

## Troubleshooting: error -> cause -> fix

| Error | Cause | Fix |
|---|---|---|
| `'git' is not recognized` | Git not installed / not in PATH | Install Git for Windows with PATH option, reopen PowerShell, `git --version`. Or GitHub Code > Download ZIP. |
| `& was unexpected` / `Get-NetIPAddress not recognized` / `$env:` cd fails | Command Prompt, not PowerShell | Type `powershell`, Enter. Prompt must start with `PS`. |
| Script blocked / execution policy | PowerShell policy | `Set-ExecutionPolicy -Scope Process Bypass -Force` in that window, then run the script. |
| `HashPepper` does not exist | Old/incomplete copy | Fresh `git clone`; file is `src\AutoNexaBackend\Services\HashPepper.cs`. Run `0-CHECK-SETUP.ps1`. |
| `AUTONEXA_MYSQL_CONNECTION is not set` | New/closed terminal lost settings | Run `.\1-START-BACKEND.ps1`; it asks Password 2 + Password 3 itself. Keep window open. |
| `Access denied for user 'autonexa_app' (using password: NO)` | Password did not reach backend | Use `1-START-BACKEND.ps1` (direct connection string). Do not use DbConnectionStringBuilder. |
| `Access denied ... (using password: YES)` | Wrong Password 2 | Type the `autonexa_app` password, not root/Gmail/Admin. Reset it in Workbench Users and Privileges if forgotten. |
| `Couldn't find a project to run` | Bare `dotnet run` in repo root | `dotnet run --project src\AutoNexaBackend` or `.\1-START-BACKEND.ps1`. |
| `XA5300` Java SDK not found | No JDK / JAVA_HOME wrong | Install OpenJDK 21 or set `JAVA_HOME`. Build script auto-finds common JDK folders. |
| `NU1301` / `No such host is known (api.nuget.org)` | No internet for NuGet | Connect internet, retry. First build cannot be offline. Later builds reuse cache; redirect with `NUGET_PACKAGES`/`TEMP` to a drive with space. |
| Build fails, disk full | C drive nearly full | Clone to short path on drive with space, e.g. `E:\AutoNexa_Updated`. Check with `0-CHECK-SETUP.ps1`. |
| `adb install` fails, no failure code | Incremental install rejected | Build script retries `--no-incremental`. Unlock phone, allow Install via USB. |
| No device / unauthorized | USB debugging off or not allowed | Unlock phone, tap Allow popup, File Transfer mode, data cable. Run `2-CONNECT-PHONE.ps1` for exact message. |
| Phone: could not reach `http://192.168...:5080` | Wrong IP, different Wi-Fi, backend stopped, firewall | Same Wi-Fi; backend window open; use Wi-Fi IP not Ethernet IP; phone browser `http://<Wi-Fi-IP>:5080/api/health` must show OK; allow TCP 5080 in Administrator PowerShell (step 5A). Enter IP in app Login > gear icon > Save + Test Server. |
| OTP email not received, Admin OTP works | SMTP is proven; signup silent branch | Buyer email already in database or CNIC already used: app shows success but sends nothing (anti-enumeration). Use a brand-new email, CNIC empty, or tap Resend once for unverified account. Wait 60s between resends; max 5 OTP/hour. |
| OTP email not received at all | Wrong Password 3 / SMTP | Restart with `1-START-BACKEND.ps1`; it checks Gmail login first (465, then 587 if the connection drops) and stops with the exact reason. `AuthenticationException` / SMTP 535 = Gmail rejected Password 3; it must be the 16-letter App Password for the project Gmail, no spaces, not the Gmail account password. `IOException` = connection dropped by network/firewall/antivirus, not proof Password 3 is wrong; allow outbound ports 465/587. Check spam. `[Auth] PasswordReset OTP not sent` means Admin/unknown/inactive/cap branch. |
| Login works on one PC, password rejected on another | Pepper folder different | Keep `AUTONEXA_DATA_DIR` pointing at the folder with the original `.autonexa-pepper`, same uploads folder. Never delete the pepper file. |
| Double folder after unzip | Extracted into same-name folder | `cd` one folder deeper, or extract again into the parent folder. Folder must contain `AutoNexaAndroid.sln`. |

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


## Single Cars page (separate from group deals)

Single Cars tab is like a normal used-car marketplace: dealer taps
**Add Single Car + Pictures**, adds price, year, engine cc, fuel,
transmission, mileage, condition, city and pictures. The car stays
hidden until Admin approves it. Buyer opens Single Cars, opens detail,
and taps **Enquire / Buy Single**; this sends an enquiry ticket.
No money is paid in the app for a single car. Group Deals tab stays
separate for group bargaining.

## Dealer account also buys

A Dealer account gets buyer features too: Single Cars enquiry, join
another dealer's group deal, wishlist, favourites, bookings and
support, plus dealer add single cars/deals and quotes. A dealer
cannot join their own deal.

Convert an existing Buyer account to Dealer (same email/password,
data preserved, login again after): stop backend (Ctrl+C), then run
the safe script. It asks for the real Buyer email and Password 2
(hidden), refuses placeholder text, and does NOT start the backend:

```powershell
.\6-CONVERT-TO-DEALER.ps1
```

Then start the backend with `.\1-START-BACKEND.ps1` (Password 2 +
Password 3) so OTP email works, and login with same email/password.
Terminal commands never start the web host; an unknown command exits
with an error instead.

Admin can also change Buyer/Dealer role in Admin > Users.
