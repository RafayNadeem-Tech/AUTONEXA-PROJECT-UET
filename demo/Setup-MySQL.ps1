$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
trap { $_.Exception.Message | Set-Content data3306/status.txt; throw $_ }
$Host.UI.RawUI.WindowTitle = "AutoNexa - MySQL 3306 demo setup"
New-Item -ItemType Directory -Force -Path data3306 | Out-Null
if (Test-Path 'data3306/demo.xml') { Write-Host "Already provisioned."; exit 0 }
$mysql = Join-Path $env:ProgramFiles "MySQL\MySQL Server 8.0\bin\mysql.exe"
$pw = "Demo!" + [guid]::NewGuid().ToString("N") + "7a"
$account = 'an_demo_' + [guid]::NewGuid().ToString('N').Substring(0,10)
$ss = [System.Security.SecureString]::new()
foreach($ch in $pw.ToCharArray()) { $ss.AppendChar($ch) }
$cred = [pscredential]::new($account,$ss)
Export-Clixml -InputObject $cred -LiteralPath "$PSScriptRoot\data3306\pending.xml"
Write-Host "Create a NEW autonexa_demo schema and local demo account on MySQL80."
Write-Host "The original autonexa database will not be changed."
Write-Host "Enter your MySQL root password below. Only mysql.exe receives it."

@"
CREATE DATABASE autonexa_demo CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
CREATE USER '$account'@'localhost' IDENTIFIED BY '$pw';
GRANT ALL PRIVILEGES ON autonexa_demo.* TO '$account'@'localhost';
"@ | & $mysql --no-defaults --protocol=TCP "--host=127.0.0.1" "--port=3306" "--user=root" "--ssl-mode=REQUIRED" --password --batch

if ($LASTEXITCODE -ne 0) { throw "Setup failed. Check the MySQL error above." }
Rename-Item -LiteralPath data3306/pending.xml -NewName demo.xml
"Demo schema created." | Set-Content data3306/status.txt
Write-Host "Demo schema created."
