# Build + install + connect + open. Backend must already be running.
# After install, use Wi-Fi (Login > Server box > laptop IP) or USB.
$env:Path = "D:\AutoNexa-Dev\dotnet;$env:Path"
$sdk = @("D:\AutoNexa-Dev\Android\Sdk", "E:\AutoNexa-Dev\Android\Sdk") |
       Where-Object { Test-Path "$_\platform-tools\adb.exe" } | Select-Object -First 1
if (-not $sdk) { Write-Host "STOP: Android SDK not found on D/E drive."; pause; exit }
$env:ANDROID_HOME = $sdk
dotnet build src\AutoNexaAndroid\AutoNexaAndroid.csproj -c Debug -f net11.0-android -p:AndroidPackageFormat=apk -p:EmbedAssembliesIntoApk=true -p:AndroidUseSharedRuntime=false -p:AndroidSdkDirectory="$sdk"
if ($LASTEXITCODE -ne 0) { Write-Host "BUILD FAILED. Send screenshot."; pause; exit }
$apk = Get-ChildItem src\AutoNexaAndroid\bin\Debug\net11.0-android -Recurse -Filter *.apk | Select-Object -First 1 -ExpandProperty FullName
& "$sdk\platform-tools\adb.exe" install -r -d $apk
& "$sdk\platform-tools\adb.exe" reverse tcp:5080 tcp:5080
& "$sdk\platform-tools\adb.exe" shell monkey -p com.autonexa.app -c android.intent.category.LAUNCHER 1
Write-Host "Done. Wi-Fi: Login > Server (Wi-Fi demo) > laptop IP > Save + Test."
pause
