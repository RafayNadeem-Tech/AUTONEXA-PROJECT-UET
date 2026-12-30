# Shared phone/Java finder for the numbered scripts.
# Dot-source normally:  . "$PSScriptRoot\PhoneTools.ps1"
# With -CheckOnly it never throws; $adb/$sdk stay $null when missing
# (used by 0-CHECK-SETUP.ps1).
param([switch]$CheckOnly)
if (!$CheckOnly) { $ErrorActionPreference = 'Stop' }
$sdk = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, "$env:LOCALAPPDATA\Android\Sdk",
    "${env:ProgramFiles(x86)}\Android\android-sdk", "C:\AutoNexa-Dev\Android\Sdk",
    "D:\AutoNexa-Dev\Android\Sdk", "E:\AutoNexa-Dev\Android\Sdk") |
    Where-Object { $_ -and (Test-Path "$_\platform-tools\adb.exe") } | Select-Object -First 1
$adb = $null
if ($sdk) { $adb = "$sdk\platform-tools\adb.exe" }
else {
    $found = Get-Command adb.exe -ErrorAction SilentlyContinue
    if ($found) { $adb = $found.Source; $sdk = Split-Path (Split-Path $adb) }
    elseif (!$CheckOnly) {
        throw 'Android SDK not found. Run .\0-CHECK-SETUP.ps1. Install Android SDK platform-tools or set ANDROID_HOME to the SDK folder (checked %LOCALAPPDATA%\Android\Sdk and C/D/E:\AutoNexa-Dev\Android\Sdk).'
    }
}
function Invoke-PhoneAdb {
    & $adb @args
    if ($LASTEXITCODE -ne 0) { throw "adb $($args[0]) failed. Check USB debugging and device authorization." }
}
# Find a JDK so the Android build does not fail with XA5300.
function Find-JavaHome {
    $candidates = @($env:JAVA_HOME,
        'C:\AutoNexa-Dev\Java\jdk', 'D:\AutoNexa-Dev\Java\jdk',
        'E:\AutoNexa-Dev\Java\jdk')
    foreach ($root in @("$env:ProgramFiles\Microsoft",
            "$env:ProgramFiles\OpenJDK",
            "$env:ProgramFiles\Eclipse Adoptium",
            "$env:ProgramFiles\Java")) {
        if (Test-Path $root) {
            $candidates += Get-ChildItem $root -Directory -ErrorAction SilentlyContinue |
                Sort-Object Name -Descending | ForEach-Object { $_.FullName }
        }
    }
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path "$candidate\bin\javac.exe")) {
            return $candidate
        }
    }
    $java = Get-Command javac.exe -ErrorAction SilentlyContinue
    if ($java) { return (Split-Path (Split-Path $java.Source)) }
    return $null
}
# Return the one authorized phone serial, or throw an exact fix.
function Get-OnePhoneSerial {
    $lines = & $adb devices
    $devices = @()
    foreach ($line in $lines) {
        if ($line -match '^(\S+)\s+(device|unauthorized|offline)\s*$') {
            $devices += [pscustomobject]@{ Serial = $Matches[1]; State = $Matches[2] }
        }
    }
    $ready = @($devices | Where-Object { $_.State -eq 'device' })
    if ($ready.Count -eq 1) { return $ready[0].Serial }
    if ($devices | Where-Object { $_.State -eq 'unauthorized' }) {
        throw 'Phone is unauthorized. Unlock the phone, tap Allow on the USB debugging popup, then run this script again. If no popup: Developer options > Revoke USB debugging authorizations, reconnect cable.'
    }
    if ($ready.Count -gt 1) {
        throw 'More than one phone is connected. Disconnect the extra phone and run this script again.'
    }
    throw 'No phone found. Connect USB cable, unlock phone, enable Developer options > USB debugging, set USB mode to File Transfer, try another data cable/port, then run this script again. Wi-Fi alternative: backend running, same Wi-Fi, app Login > gear icon > type laptop Wi-Fi IP > Save + Test Server.'
}
