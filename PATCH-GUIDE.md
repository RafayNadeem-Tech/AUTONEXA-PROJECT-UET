# SUPERSEDED (24 Dec 2026): use README.md / the DesignAB MySQL guide.
# This old patch guide is kept for history only. The stack is now
# C#/.NET + MySQL 8.0 (AUTONEXA_MYSQL_CONNECTION), laptop D drive,
# Wi-Fi or USB phone connection. Do not follow the old steps below.

# AutoNexa Patch Guide - Compare, Dealer Cars/Pictures, Password Show/Hide

Simple English. Small patch, no full app download needed.

## What is new

### 1. Comparison panel symmetrical
- One table: first column is row name, then one equal column for each car.
- Picture, car name and group price on top for every car.
- Sections: Price, Car details, Delivery.
- Green + "Best" shows better value. Tie = no Best mark.
- Saving is green. Group price is gold and bold.
- 3 cars scroll sideways together. Rows stay aligned, text does not break price.

### 2. Dealer can add car details + pictures
- Dealer login -> Profile -> Dealer -> My cars -> Add Car + Pictures.
- Dealer saves car details first, then uploads pictures from gallery.
- Dealer can edit only own cars and upload/delete/make-main pictures only on own cars.
- New dealer car is hidden and "Pending Admin approval".
- Buyers cannot see pending/rejected dealer cars.
- Admin login -> Profile -> Admin -> Cars & Deals -> Approve Car / Reject Car.
- Approved car becomes visible. Editing an approved dealer car sends it back to Pending/hidden.
- Admin car upload still works same as before.

### 3. Password Show/Hide button
- Login, Sign Up, Forgot/Reset Password, Change Password, Delete Account.
- Tap Show to see password, Hide to hide it again.

Also included earlier phone fixes: price wrapping, OTP screen crash style,
embedded Debug APK, placeholder SVG crash fix.

## Apply patch on Rafay PC

1. Extract `AutoNexa_v4_Compare_DealerPictures_PasswordEye_Patch.zip`
   into `E:\AutoNexa_AndroidApp_v4_Rich` (folder with `AutoNexaAndroid.sln`).
   Allow overwrite.
2. PowerShell in that folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\APPLY-PATCH.ps1
```

3. Restart backend so new database columns are created.
   Backend window: Ctrl+C, then run backend again in SAME window where
   SMTP variables are set:

```powershell
dotnet run --project src\AutoNexaBackend
```

Existing database/Admin/cars stay. New columns are added automatically.
Existing cars stay Approved.

4. Second PowerShell, build + install app:

```powershell
dotnet build src\AutoNexaAndroid\AutoNexaAndroid.csproj -c Debug -f net11.0-android -p:AndroidSdkDirectory="E:\AutoNexa-Dev\Android\Sdk"
$apk = Get-ChildItem src\AutoNexaAndroid\bin\Debug\net11.0-android -Recurse -Filter *.apk | Select-Object -First 1 -ExpandProperty FullName
& "E:\AutoNexa-Dev\Android\Sdk\platform-tools\adb.exe" install -r -d $apk
& "E:\AutoNexa-Dev\Android\Sdk\platform-tools\adb.exe" reverse tcp:5080 tcp:5080
& "E:\AutoNexa-Dev\Android\Sdk\platform-tools\adb.exe" shell monkey -p com.autonexa.app -c android.intent.category.LAUNCHER 1
```

## Test checklist

1. Login screen: tap Show/Hide beside password.
2. Cars: add 2-3 cars with + Compare, open Compare. Check equal columns.
3. Dealer account: Profile -> Dealer -> Add Car + Pictures, save, upload 1 picture.
4. Buyer/public Cars: dealer car must NOT show yet.
5. Admin: Cars & Deals, dealer car shows Pending, tap Approve Car.
6. Cars: approved dealer car now shows with picture.
7. Dealer edits approved car: it goes Pending/hidden again until Admin approves.

## Checker result

- Backend build (temporary net8 copy, this machine has no net11): 0 warnings, 0 errors.
- API tests: 99/99 passed, including dealer ownership, pending hidden,
  picture upload own-only, Admin approve/reject, edit re-pending.
- XAML audit: 40 files parse, 0 style target mismatches, handlers present.
- Phone proof is Rafay PC/Redmi build + test above.
