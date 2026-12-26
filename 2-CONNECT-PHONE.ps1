# USB fallback: run after every USB reconnect (Huawei/Redmi).
# Wi-Fi demo needs no cable and no adb: see README step 5A.
$adb = @("D:\AutoNexa-Dev\Android\Sdk\platform-tools\adb.exe",
         "E:\AutoNexa-Dev\Android\Sdk\platform-tools\adb.exe") |
       Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $adb) { $adb = (Get-Command adb -ErrorAction SilentlyContinue).Source }
if (-not $adb) { Write-Host "STOP: adb.exe not found on D/E drive or PATH."; pause; exit }
& $adb devices
& $adb reverse tcp:5080 tcp:5080
Write-Host "Phone tunnel ready. In app tap Use USB (localhost), then login."
pause
