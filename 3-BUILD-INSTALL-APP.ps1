. "$PSScriptRoot\PhoneTools.ps1"
$app = "$PSScriptRoot\src\AutoNexaAndroid"
dotnet build "$app\AutoNexaAndroid.csproj" -c Debug -f net11.0-android "-p:AndroidSdkDirectory=$sdk"
if ($LASTEXITCODE -ne 0) { throw 'Android build failed.' }
$apk = "$app\bin\Debug\net11.0-android\com.autonexa.app-Signed.apk"
if (!(Test-Path -LiteralPath $apk)) { throw "Signed debug APK missing at $apk" }
Invoke-PhoneAdb install -r $apk
Invoke-PhoneAdb reverse tcp:5080 tcp:5080
Invoke-PhoneAdb shell monkey -p com.autonexa.app -c android.intent.category.LAUNCHER 1
Write-Host "Installed. Select USB (localhost) or save the laptop Wi-Fi IP on the login screen."
