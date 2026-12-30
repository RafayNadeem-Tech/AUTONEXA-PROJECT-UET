# Connect the phone to the backend through USB (adb reverse).
# Backend must already be running (.\1-START-BACKEND.ps1).
# Wi-Fi instead: same Wi-Fi, app Login > gear icon > type the
# laptop Wi-Fi IP (not Ethernet IP) > Save + Test Server.
param(
    [ValidateSet(5080,5091,5092)][int]$BackendPort = 5080,
    [switch]$Watch
)
. "$PSScriptRoot\PhoneTools.ps1"
$serial = Get-OnePhoneSerial
Write-Host "Phone: $serial"
$target = "tcp:$BackendPort"
Invoke-PhoneAdb -s $serial reverse tcp:5080 $target
Write-Host "USB localhost connected to port $BackendPort."
Write-Host 'In the app login screen select Use USB (localhost).'
# Show Wi-Fi IPs for the no-cable option. Ethernet IP does not work
# for a phone on Wi-Fi; use the Wi-Fi adapter address.
try {
    $ips = Get-NetIPAddress -AddressFamily IPv4 -ErrorAction Stop |
        Where-Object { $_.IPAddress -like '192.168.*' -or $_.IPAddress -like '10.*' } |
        Select-Object InterfaceAlias, IPAddress
    if ($ips) {
        Write-Host 'Laptop IPs (use the Wi-Fi one in the app gear settings):'
        $ips | Format-Table -AutoSize | Out-String | Write-Host
        Write-Host 'Phone browser test: http://<Wi-Fi-IP>:5080/api/health must show {"status":"OK"}.'
        Write-Host 'If it fails: same Wi-Fi? backend window open? Firewall rule for TCP 5080 (Administrator PowerShell, see README)?'
    }
} catch { }
if ($Watch) {
    Write-Host 'Watching this phone for reconnections. Press Ctrl+C to stop.'
    while ($true) {
        Start-Sleep -Seconds 4
        $attached = & $adb devices
        if (!($attached -match ('^' + [regex]::Escape($serial) + '\s+device$'))) { continue }
        $routes = & $adb -s $serial reverse --list
        if ($LASTEXITCODE -ne 0) { continue }
        $existing = $routes | Where-Object { $_ -match '\stcp:5080\s' }
        if ($existing) {
            if ($existing -notmatch ("\s$target\s*$")) {
                Write-Host 'Another server was selected. Stopping the watcher.'
                break
            }
            continue
        }
        & $adb -s $serial reverse tcp:5080 $target
        if ($LASTEXITCODE -eq 0) { Write-Host 'Phone reconnected.' }
    }
}
