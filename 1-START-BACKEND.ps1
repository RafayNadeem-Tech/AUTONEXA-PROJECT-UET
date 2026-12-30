# Start the AutoNexa backend. Gmail SMTP settings are already in this
# script (host, port, user, from, SSL) - they are not secrets.
# You only type two passwords, hidden, and they are never saved:
#   Password 2 - autonexa_app project-database password
#   Password 3 - 16-letter Gmail App Password for OTP email
# Any AUTONEXA_* environment variable already set wins over the
# defaults below, so hosting/other setups can override everything.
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
    if (!$env:AUTONEXA_MYSQL_CONNECTION) {
        $plainDbPassword = Read-PrivateValue 'PASSWORD 2 - Type the autonexa_app project-database password'
        # Direct string with a quoted password. Do NOT use
        # DbConnectionStringBuilder: it hides the password, and the
        # backend then fails with "using password: NO".
        $quotedDbPassword = $plainDbPassword.Replace('"', '""')
        $env:AUTONEXA_MYSQL_CONNECTION = 'Server=127.0.0.1;Port=3306;Database=autonexa;User ID=autonexa_app;Password="' + $quotedDbPassword + '";AllowPublicKeyRetrieval=True'
        $plainDbPassword = $null
        $quotedDbPassword = $null
    }
    if (!$env:AUTONEXA_SMTP_HOST) { $env:AUTONEXA_SMTP_HOST = 'smtp.gmail.com' }
    if (!$env:AUTONEXA_SMTP_PORT) { $env:AUTONEXA_SMTP_PORT = '465' }
    if (!$env:AUTONEXA_SMTP_USER) { $env:AUTONEXA_SMTP_USER = 'autonexa.official.pk@gmail.com' }
    if (!$env:AUTONEXA_SMTP_FROM) { $env:AUTONEXA_SMTP_FROM = 'autonexa.official.pk@gmail.com' }
    if (!$env:AUTONEXA_SMTP_SSL) { $env:AUTONEXA_SMTP_SSL = 'true' }
    if (!$env:AUTONEXA_SMTP_PASSWORD) {
        $env:AUTONEXA_SMTP_PASSWORD = Read-PrivateValue 'PASSWORD 3 - Paste the 16-letter Gmail App Password, no spaces'
    }
    $env:AUTONEXA_SMTP_PASSWORD = $env:AUTONEXA_SMTP_PASSWORD.Replace(' ', '').Trim()
    if ($env:AUTONEXA_SMTP_PASSWORD.Length -ne 16) {
        throw 'Gmail App Password must be 16 characters. Run this script again and paste Password 3 without spaces.'
    }
    Write-Host 'Starting AutoNexa backend. Keep this window open.'
    Write-Host 'Health check: http://localhost:5080/api/health'
    dotnet run --project "$PSScriptRoot\src\AutoNexaBackend" -- @args
    if ($LASTEXITCODE -ne 0) { throw 'Backend command failed. See the error above.' }
} finally {
    foreach ($key in $keys) {
        [Environment]::SetEnvironmentVariable($key, $previous[$key])
    }
}
