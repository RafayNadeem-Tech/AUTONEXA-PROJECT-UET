# Start the local demo server with the existing MySQL schema.
$ErrorActionPreference = 'Stop'
function Read-PrivateValue([string]$prompt) {
    $secret = Read-Host $prompt -AsSecureString
    return [System.Net.NetworkCredential]::new('', $secret).Password
}
$previousDb = $env:AUTONEXA_MYSQL_CONNECTION
$previousMail = $env:AUTONEXA_SMTP_PASSWORD
try {
    if (!$env:AUTONEXA_UPLOAD_DIR) { $env:AUTONEXA_UPLOAD_DIR = "$PSScriptRoot\uploads" }
    if (!$env:AUTONEXA_URLS) { $env:AUTONEXA_URLS = 'http://0.0.0.0:5080' }
    if (!$previousDb) {
        $db = New-Object System.Data.Common.DbConnectionStringBuilder
        $db.ConnectionString = 'Server=127.0.0.1;Port=3306;Database=autonexa;User ID=autonexa_app;AllowPublicKeyRetrieval=True'
        $db['Password'] = Read-PrivateValue 'MySQL password for autonexa_app'
        $env:AUTONEXA_MYSQL_CONNECTION = $db.ConnectionString
        $db.Clear()
    }
    if (!$env:AUTONEXA_SMTP_HOST) { $env:AUTONEXA_SMTP_HOST = 'smtp.gmail.com' }
    if (!$env:AUTONEXA_SMTP_PORT) { $env:AUTONEXA_SMTP_PORT = if ($env:AUTONEXA_SMTP_HOST -eq 'smtp.gmail.com') { '465' } else { '587' } }
    if (!$env:AUTONEXA_SMTP_USER) { $env:AUTONEXA_SMTP_USER = Read-Host 'Email address for sending OTPs' }
    if (!$env:AUTONEXA_SMTP_FROM) { $env:AUTONEXA_SMTP_FROM = $env:AUTONEXA_SMTP_USER }
    if (!$env:AUTONEXA_SMTP_SSL) { $env:AUTONEXA_SMTP_SSL = 'true' }
    if (!$previousMail) { $env:AUTONEXA_SMTP_PASSWORD = Read-PrivateValue 'SMTP app password' }
    dotnet run --project "$PSScriptRoot\src\AutoNexaBackend" -- @args
    if ($LASTEXITCODE -ne 0) { throw 'Backend command failed. See the error above.' }
} finally {
    $env:AUTONEXA_MYSQL_CONNECTION = $previousDb
    $env:AUTONEXA_SMTP_PASSWORD = $previousMail
}
