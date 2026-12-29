param(
    [ValidateSet(5080,5091,5092)][int]$BackendPort = 5080,
    [switch]$Watch
)
. "$PSScriptRoot\PhoneTools.ps1"
Invoke-PhoneAdb devices
$serial = (Invoke-PhoneAdb get-serialno | Select-Object -First 1)
if (!$serial -or $serial -eq 'unknown') { throw 'Connect and authorize one phone first.' }
$target = "tcp:$BackendPort"
Invoke-PhoneAdb -s $serial reverse tcp:5080 $target
Write-Host "USB localhost connected to port $BackendPort."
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
