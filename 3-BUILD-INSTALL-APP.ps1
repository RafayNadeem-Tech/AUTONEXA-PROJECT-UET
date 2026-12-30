# Build the Debug app, install it on the phone, connect USB
# port 5080 to the backend, and launch the app.
# First run .\0-CHECK-SETUP.ps1. Backend must be running for login.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\PhoneTools.ps1"
$app = "$PSScriptRoot\src\AutoNexaAndroid"

# Java: auto-find so the build does not fail with XA5300.
$javaHome = Find-JavaHome
if (!$javaHome) {
    throw 'Java JDK not found (build error XA5300). Install Microsoft OpenJDK 21 or set JAVA_HOME to your JDK folder, then run this script again. Run .\0-CHECK-SETUP.ps1 for details.'
}
$env:JAVA_HOME = $javaHome
Write-Host "Java: $javaHome"
Write-Host "Android SDK: $sdk"
if ($env:NUGET_PACKAGES) { Write-Host "NuGet cache: $env:NUGET_PACKAGES" }

$serial = Get-OnePhoneSerial
Write-Host "Phone: $serial"

dotnet build "$app\AutoNexaAndroid.csproj" -c Debug -f net11.0-android "-p:AndroidSdkDirectory=$sdk" "-p:JavaSdkDirectory=$javaHome"
if ($LASTEXITCODE -ne 0) {
    Write-Host ''
    Write-Host 'Android build failed. Common causes:'
    Write-Host '  NU1301 / No such host is known: NuGet needs internet on first build. Connect internet and retry. Offline first build is not possible.'
    Write-Host '  XA5300: Java JDK not found. Install OpenJDK 21 or set JAVA_HOME.'
    Write-Host '  Disk full: free space or redirect cache: $env:NUGET_PACKAGES="E:\AutoNexa-Dev\nuget"; $env:TEMP="E:\AutoNexa-Dev\temp"; $env:TMP=$env:TEMP'
    Write-Host '  Run .\0-CHECK-SETUP.ps1 and fix every MISSING line.'
    throw 'Android build failed. See the error above.'
}
$apk = "$app\bin\Debug\net11.0-android\com.autonexa.app-Signed.apk"
if (!(Test-Path -LiteralPath $apk)) { throw "Signed debug APK missing at $apk" }

# Install. Some phones silently fail incremental install with no
# failure code; fall back to --no-incremental automatically.
& $adb -s $serial install -r $apk
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Normal install failed. Retrying with --no-incremental. Keep phone unlocked and tap Install if asked.'
    & $adb -s $serial install -r --no-incremental $apk
    if ($LASTEXITCODE -ne 0) {
        throw 'Install failed. Unlock phone, allow Install via USB in Developer options, check phone storage, then run this script again.'
    }
}
Invoke-PhoneAdb -s $serial reverse tcp:5080 tcp:5080
Invoke-PhoneAdb -s $serial shell monkey -p com.autonexa.app -c android.intent.category.LAUNCHER 1
Write-Host 'Installed and launched. Select Use USB (localhost), or save the laptop Wi-Fi IP in login gear settings.'
Write-Host 'Backend must be running: .\1-START-BACKEND.ps1 (type Password 2 + Password 3).'
