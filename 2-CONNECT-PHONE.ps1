. "$PSScriptRoot\PhoneTools.ps1"
Invoke-PhoneAdb devices
Invoke-PhoneAdb reverse tcp:5080 tcp:5080
Write-Host "Phone tunnel ready. In the app select USB (localhost)."
