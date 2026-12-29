# Start from a dedicated PowerShell window on the Windows machine running MySQL80.
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\PhoneTools.ps1"
Push-Location "$PSScriptRoot\demo"
try {
    dotnet build Demo.csproj
    if ($LASTEXITCODE -ne 0) { throw 'Demo build failed.' }
    if (!(Test-Path data3306/demo.xml)) { & .\Setup-MySQL.ps1 }
    $cred = Import-Clixml -LiteralPath data3306/demo.xml
    Invoke-PhoneAdb reverse tcp:5080 tcp:5091
    try {
        $env:AN_DEMO_USER = $cred.UserName
        $env:AN_DEMO_PASS = $cred.GetNetworkCredential().Password
        Write-Host 'Use USB (localhost) in the Debug app. Open demo\data3306\inbox.txt for test mail.'
        dotnet bin/Debug/net11.0/Demo.dll
        if ($LASTEXITCODE -ne 0) { throw 'Demo stopped unexpectedly. Check the messages above.' }
    } finally {
        $env:AN_DEMO_USER = $null
        $env:AN_DEMO_PASS = $null
        & $adb reverse --remove tcp:5080
    }
} finally { Pop-Location }
