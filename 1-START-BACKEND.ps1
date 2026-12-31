# Start the AutoNexa backend. Gmail SMTP settings are already in this
# script (host, port, user, from, SSL) - they are not secrets.
# You only type two passwords, hidden, and they are never saved:
#   Password 2 - autonexa_app project-database password
#   Password 3 - 16-letter Gmail App Password for OTP email
# Gmail settings and both passwords are set fresh on every run.
# An old wrong password left in this PowerShell window must never be
# reused silently. Hosting setups should use their own secret store.
$ErrorActionPreference = 'Stop'
function Read-PrivateValue([string]$prompt) {
    $secret = Read-Host $prompt -AsSecureString
    return [System.Net.NetworkCredential]::new('', $secret).Password
}
$keys = @('AUTONEXA_MYSQL_CONNECTION','AUTONEXA_SMTP_PASSWORD',
    'AUTONEXA_SMTP_HOST','AUTONEXA_SMTP_PORT','AUTONEXA_SMTP_USER',
    'AUTONEXA_SMTP_FROM','AUTONEXA_SMTP_SSL','AUTONEXA_UPLOAD_DIR',
    'AUTONEXA_DATA_DIR','AUTONEXA_URLS')
$previous = @{}
foreach ($key in $keys) {
    $previous[$key] = [Environment]::GetEnvironmentVariable($key)
}
try {
    if (!$env:AUTONEXA_UPLOAD_DIR) { $env:AUTONEXA_UPLOAD_DIR = "$PSScriptRoot\uploads" }
    if (!$env:AUTONEXA_DATA_DIR) { $env:AUTONEXA_DATA_DIR = $PSScriptRoot }
    if (!$env:AUTONEXA_URLS) { $env:AUTONEXA_URLS = 'http://0.0.0.0:5080' }
    $plainDbPassword = Read-PrivateValue 'PASSWORD 2 - Type the autonexa_app project-database password'
    # Direct string with a quoted password. Do NOT use
    # DbConnectionStringBuilder: it hides the password, and the
    # backend then fails with "using password: NO".
    $quotedDbPassword = $plainDbPassword.Replace('"', '""')
    $env:AUTONEXA_MYSQL_CONNECTION = 'Server=127.0.0.1;Port=3306;Database=autonexa;User ID=autonexa_app;Password="' + $quotedDbPassword + '";AllowPublicKeyRetrieval=True'
    $plainDbPassword = $null
    $quotedDbPassword = $null
    $env:AUTONEXA_SMTP_HOST = 'smtp.gmail.com'
    $env:AUTONEXA_SMTP_PORT = '465'
    $env:AUTONEXA_SMTP_USER = 'autonexa.official.pk@gmail.com'
    $env:AUTONEXA_SMTP_FROM = 'autonexa.official.pk@gmail.com'
    $env:AUTONEXA_SMTP_SSL = 'true'
    $env:AUTONEXA_SMTP_PASSWORD = Read-PrivateValue 'PASSWORD 3 - Paste the 16-letter Gmail App Password, no spaces'
    $env:AUTONEXA_SMTP_PASSWORD = $env:AUTONEXA_SMTP_PASSWORD.Replace(' ', '').Trim()
    if ($env:AUTONEXA_SMTP_PASSWORD.Length -ne 16) {
        throw 'Gmail App Password must be 16 characters. Run this script again and paste Password 3 without spaces.'
    }
    Write-Host 'Checking Gmail SMTP login (no email is sent)...'
    Write-Host 'Port 465 direct TLS first; if the connection drops, port 587 STARTTLS is tried.'
    $tempDir = if ($env:TEMP) { $env:TEMP } else { [System.IO.Path]::GetTempPath() }
    $checkLog = Join-Path $tempDir 'autonexa-check-smtp.log'
    dotnet run --project "$PSScriptRoot\src\AutoNexaBackend" -- check-smtp *> $checkLog
    $checkExit = $LASTEXITCODE
    $checkOutput = Get-Content $checkLog -ErrorAction SilentlyContinue
    $checkOutput | ForEach-Object { Write-Host $_ }
    if ($checkExit -ne 0) {
        if ($checkOutput -match 'AuthenticationException|SMTP status 535|rejected the login') {
            throw 'Gmail rejected Password 3. It must be the 16-letter App Password for autonexa.official.pk@gmail.com, not the Gmail account password. Create/check it in that Google account, then run this script again.'
        }
        throw 'Gmail SMTP connection failed on ports 465 and 587 (connection dropped). This is network, firewall or antivirus blocking SMTP, not proof Password 3 is wrong. Check internet, allow dotnet/outbound ports 465 and 587 in firewall/antivirus, then run this script again.'
    }
    $working = $checkOutput | Select-String 'AUTONEXA_SMTP_WORKING_PORT=(\d+)' | Select-Object -Last 1
    if ($working) {
        $env:AUTONEXA_SMTP_PORT = $working.Matches[0].Groups[1].Value
    }
    Write-Host "Gmail SMTP login OK on port $env:AUTONEXA_SMTP_PORT. Starting AutoNexa backend. Keep this window open."
    Write-Host 'Health check: http://localhost:5080/api/health'
    dotnet run --project "$PSScriptRoot\src\AutoNexaBackend" -- @args
    if ($LASTEXITCODE -ne 0) { throw 'Backend command failed. See the error above.' }
} finally {
    foreach ($key in $keys) {
        [Environment]::SetEnvironmentVariable($key, $previous[$key])
    }
}
