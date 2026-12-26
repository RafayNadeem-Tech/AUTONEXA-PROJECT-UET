# AutoNexa backend starter (C#/.NET + MySQL). Run from project folder:
#   powershell -ExecutionPolicy Bypass -File .\1-START-BACKEND.ps1
# MySQL must already be running (service MySQL80) and the schema must
# already be run once in Workbench (database\autonexa_mysql_schema.sql).
# Passwords are typed at prompts on this laptop ONLY. Never edit them
# into this file, never screenshot them, never send them in chat.
$env:Path = "D:\AutoNexa-Dev\dotnet;$env:Path"
$env:AUTONEXA_UPLOAD_DIR = "$PWD\uploads"
$env:AUTONEXA_URLS = "http://0.0.0.0:5080"
$mysqlPassword = Read-Host "Type the autonexa_app MySQL password"
$env:AUTONEXA_MYSQL_CONNECTION = "Server=127.0.0.1;Port=3306;Database=autonexa;User ID=autonexa_app;Password=$mysqlPassword;AllowPublicKeyRetrieval=True"
Remove-Variable mysqlPassword
$env:AUTONEXA_SMTP_HOST = "smtp.gmail.com"
$env:AUTONEXA_SMTP_PORT = "587"
$env:AUTONEXA_SMTP_USER = "autonexa.official.pk@gmail.com"
$env:AUTONEXA_SMTP_FROM = "autonexa.official.pk@gmail.com"
$env:AUTONEXA_SMTP_SSL = "true"
$env:AUTONEXA_SMTP_PASSWORD = Read-Host "Paste the 16-letter Gmail App Password (no spaces)"
Write-Host "App Password length:" $env:AUTONEXA_SMTP_PASSWORD.Length
if ($env:AUTONEXA_SMTP_PASSWORD.Length -ne 16) { Write-Host "STOP: App Password must be 16 characters."; pause; exit }
Write-Host "Backend: http://0.0.0.0:5080  MySQL: 127.0.0.1:3306/autonexa (backend only)"
Write-Host "Wi-Fi demo: ipconfig IPv4 -> phone browser http://<laptop-IP>:5080/api/health"
dotnet run --project src\AutoNexaBackend
pause
