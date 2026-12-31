# Convert an existing Buyer account to Dealer, safely.
# - Asks for the REAL Buyer email (placeholder text is refused).
# - Password 2 (autonexa_app database password) is typed hidden,
#   never saved, never printed, and cleared when this script ends.
# - Account data, bookings, wishlist and history are preserved.
# - The backend is NOT started. After conversion, start it with
#   1-START-BACKEND.ps1 and login with same email + password + OTP.
$ErrorActionPreference = 'Stop'
function Read-PrivateValue([string]$prompt) {
    $secret = Read-Host $prompt -AsSecureString
    return [System.Net.NetworkCredential]::new('', $secret).Password
}
$keys = @('AUTONEXA_MYSQL_CONNECTION','AUTONEXA_CONVERT_EMAIL',
    'AUTONEXA_UPLOAD_DIR','AUTONEXA_DATA_DIR')
$previous = @{}
foreach ($key in $keys) {
    $previous[$key] = [Environment]::GetEnvironmentVariable($key)
}
try {
    $email = (Read-Host 'Type the REAL Buyer email to convert to Dealer').Trim().ToLowerInvariant()
    if (!$email -or $email -match 'your-|example|placeholder' -or
        $email -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') {
        throw 'That is not a real email address. Nothing was changed. Run this script again and type the real Buyer email.'
    }
    if (!$env:AUTONEXA_UPLOAD_DIR) { $env:AUTONEXA_UPLOAD_DIR = "$PSScriptRoot\uploads" }
    if (!$env:AUTONEXA_DATA_DIR) { $env:AUTONEXA_DATA_DIR = $PSScriptRoot }
    $plainDbPassword = Read-PrivateValue 'PASSWORD 2 - Type the autonexa_app project-database password'
    $quotedDbPassword = $plainDbPassword.Replace('"', '""')
    $env:AUTONEXA_MYSQL_CONNECTION = 'Server=127.0.0.1;Port=3306;Database=autonexa;User ID=autonexa_app;Password="' + $quotedDbPassword + '";AllowPublicKeyRetrieval=True'
    $plainDbPassword = $null
    $quotedDbPassword = $null
    $env:AUTONEXA_CONVERT_EMAIL = $email
    Write-Host "Converting $email to Dealer (backend will NOT start)..."
    dotnet run --project "$PSScriptRoot\src\AutoNexaBackend" -- convert-to-dealer
    if ($LASTEXITCODE -ne 0) {
        throw 'Conversion did not complete. See the message above. Nothing else was started.'
    }
    Write-Host 'Done. Now start the backend with .\1-START-BACKEND.ps1, then login in the app with the same email, same password, and the OTP sent to that email.'
} finally {
    foreach ($key in $keys) {
        [Environment]::SetEnvironmentVariable($key, $previous[$key])
    }
}
