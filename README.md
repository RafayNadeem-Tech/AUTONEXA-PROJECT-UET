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

## What you need on the laptop

- Project at `D:\AutoNexa_AndroidApp_v4`, .NET SDK at `D:\AutoNexa-Dev\dotnet`
  with MAUI Android workload, Android SDK on D drive.
- MySQL Server 8.0 + Workbench (service `MySQL80` running).
- Huawei phone (USB debugging for install; Wi-Fi for no-wire use after).
- Project Gmail `autonexa.official.pk@gmail.com` with a Gmail App Password.
  Never put any password in code, zip, Git, screenshots or chat.

## 1. Create the MySQL database (Workbench, once)

1. Open MySQL Workbench, connect as root (password typed on laptop only).
2. File > Open SQL Script > `D:\AutoNexa_AndroidApp_v4\database\autonexa_mysql_schema.sql`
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

Open PowerShell in `D:\AutoNexa_AndroidApp_v4`. Use the SAME window for
Admin creation and backend run. Variables die when the window closes.
Passwords are typed/pasted at prompts on the laptop only — never screenshot.

```powershell
$env:Path = "D:\AutoNexa-Dev\dotnet;$env:Path"
$env:AUTONEXA_UPLOAD_DIR = "$PWD\uploads"
$env:AUTONEXA_URLS = "http://0.0.0.0:5080"
$mysqlPassword = Read-Host "Type the autonexa_app MySQL password"
$env:AUTONEXA_MYSQL_CONNECTION = "Server=127.0.0.1;Port=3306;Database=autonexa;User ID=autonexa_app;Password=$mysqlPassword;AllowPublicKeyRetrieval=True"
Remove-Variable mysqlPassword
$env:AUTONEXA_SMTP_HOST = "smtp.gmail.com"
$env:AUTONEXA_SMTP_PORT = "587"
$env:AUTONEXA_SMTP_USER = "autonexa.official.pk@gmail.com"
$env:AUTONEXA_SMTP_FROM = "autonexa.official.pk@gmail.com"
$env:AUTONEXA_SMTP_SSL = "true"
$env:AUTONEXA_SMTP_PASSWORD = Read-Host "Paste the 16-letter Gmail App Password (no spaces)"
Write-Host "App Password length:" $env:AUTONEXA_SMTP_PASSWORD.Length
```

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

## 5B. USB cable (install + fallback)

Huawei: Settings > About phone > tap Build number 7 times >
System > Developer options > USB debugging ON. Cable, tap Allow.
Second PowerShell window (script `2-CONNECT-PHONE.ps1` finds adb):

```powershell
& "D:\AutoNexa-Dev\Android\Sdk\platform-tools\adb.exe" devices
& "D:\AutoNexa-Dev\Android\Sdk\platform-tools\adb.exe" reverse tcp:5080 tcp:5080
```

`devices` must show serial + `device`, not `unauthorized`. In the app tap
**Use USB (localhost)**. Run `adb reverse` again after every reconnect.

## 6. Build and install Debug APK (second window)

```powershell
$env:Path = "D:\AutoNexa-Dev\dotnet;$env:Path"
$env:ANDROID_HOME = "D:\AutoNexa-Dev\Android\Sdk"
dotnet build src\AutoNexaAndroid\AutoNexaAndroid.csproj -c Debug -f net11.0-android -p:AndroidPackageFormat=apk -p:EmbedAssembliesIntoApk=true -p:AndroidUseSharedRuntime=false -p:AndroidSdkDirectory="D:\AutoNexa-Dev\Android\Sdk"
$apk = Get-ChildItem src\AutoNexaAndroid\bin\Debug\net11.0-android -Recurse -Filter *.apk | Select-Object -First 1 -ExpandProperty FullName
& "D:\AutoNexa-Dev\Android\Sdk\platform-tools\adb.exe" install -r -d $apk
& "D:\AutoNexa-Dev\Android\Sdk\platform-tools\adb.exe" reverse tcp:5080 tcp:5080
& "D:\AutoNexa-Dev\Android\Sdk\platform-tools\adb.exe" shell monkey -p com.autonexa.app -c android.intent.category.LAUNCHER 1
```

Adjust the Android SDK path if yours differs (`3-BUILD-INSTALL-APP.ps1`
searches D/E drives). Then Wi-Fi (5A) or USB (5B), login Admin + OTP.
First jobs: Profile > Admin > Send Test Email; Cars & Deals > Add Car +
Pictures; Create Deal; Money view proof before Verify. Watch Workbench:
`SELECT` Users/Vehicles/GroupDeals/Bookings rows appear live
(`database\autonexa_demo_queries.sql`).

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

## Tests

Backend tests use a throwaway MySQL database (never the real `autonexa`):
set `AUTONEXA_TEST_MYSQL_*` if your test MySQL is not localhost root.

```powershell
dotnet build src\AutoNexaBackend\AutoNexaBackend.csproj -c Debug
python tests\api_tests.py
python tests\security_regression_tests.py
python tests\theme_static_audit.py
python tests\mysql_wifi_static_audit.py
```

## Project folders

- `src\AutoNexaAndroid` - MAUI Android app (Design A Light / B Dark).
- `src\AutoNexaBackend` - C#/.NET ASP.NET Core API + MySQL (DatabaseHelper).
- `database` - MySQL schema + teacher demo queries.
- `brand` - Golden Apex logo kit. `docs` - deployment/publish/store.
- `tests` - API, security, theme and MySQL/Wi-Fi audits.

## Not live until Rafay connects/verifies

HTTPS hosting/domain, Gmail App Password, legal/trademark checks,
Firebase push, payment gateway, SMS, NADRA CNIC verification, dealer
contracts, real car prices/pictures, public support email/website,
and phone proof of this MySQL + Wi-Fi build on the Huawei.
