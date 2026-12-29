$ErrorActionPreference = 'Stop'
$sdk = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, "$env:LOCALAPPDATA\Android\Sdk",
    "${env:ProgramFiles(x86)}\Android\android-sdk", "C:\AutoNexa-Dev\Android\Sdk",
    "D:\AutoNexa-Dev\Android\Sdk", "E:\AutoNexa-Dev\Android\Sdk") |
    Where-Object { $_ -and (Test-Path "$_\platform-tools\adb.exe") } | Select-Object -First 1
if ($sdk) { $adb = "$sdk\platform-tools\adb.exe" }
else {
    $adb = (Get-Command adb.exe -ErrorAction SilentlyContinue).Source
    if (!$adb) { throw 'Set ANDROID_HOME to an Android SDK with platform-tools installed.' }
    $sdk = Split-Path (Split-Path $adb)
}
function Invoke-PhoneAdb {
    & $adb @args
    if ($LASTEXITCODE -ne 0) { throw "adb $($args[0]) failed. Check USB debugging and device authorization." }
}
