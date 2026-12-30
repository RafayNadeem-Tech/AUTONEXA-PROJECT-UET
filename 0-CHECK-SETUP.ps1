# 0-CHECK-SETUP.ps1 - check this computer BEFORE setup/build.
# Run in PowerShell (prompt starts with PS) from the repo root:
#   Set-ExecutionPolicy -Scope Process Bypass -Force
#   .\0-CHECK-SETUP.ps1
# This script asks for NO passwords and changes nothing.
# It prints OK or MISSING for every tool, with the exact fix.
$ErrorActionPreference = 'Continue'
$script:problems = 0
function Report([bool]$ok, [string]$name, [string]$detail, [string]$fix) {
    if ($ok) { Write-Host "[OK]      $name - $detail" }
    else {
        $script:problems++
        Write-Host "[MISSING] $name - $detail"
        Write-Host "          Fix: $fix"
    }
}
Write-Host 'AutoNexa setup check (no passwords needed)'
Write-Host "Folder: $PSScriptRoot"
Write-Host ''

# PowerShell itself: this file only runs in PowerShell. If commands like
# Get-NetIPAddress say "not recognized", you are in Command Prompt:
# type powershell and press Enter. The prompt must start with PS.
Report ($PSVersionTable.PSVersion.Major -ge 5) 'PowerShell' `
    "version $($PSVersionTable.PSVersion)" `
    'Open Windows PowerShell 5.1 or PowerShell 7. Prompt must start with PS.'

# Repo files (catches double-folder unzip and partial copies).
$repoOk = (Test-Path "$PSScriptRoot\AutoNexaAndroid.sln") -and
    (Test-Path "$PSScriptRoot\src\AutoNexaBackend\Services\HashPepper.cs") -and
    (Test-Path "$PSScriptRoot\database\autonexa_mysql_schema.sql")
Report $repoOk 'Repo files' 'solution, backend, schema, HashPepper.cs' `
    'You are in the wrong folder or the copy is incomplete. cd to the folder that contains AutoNexaAndroid.sln. If unzip made a double folder (AutoNexa\AutoNexa), cd one folder deeper. Best: git clone again.'

# Git.
$git = Get-Command git.exe -ErrorAction SilentlyContinue
if ($git) { $gitDetail = (& git --version) } else { $gitDetail = 'git not recognized' }
Report ([bool]$git) 'Git' $gitDetail `
    'Install Git for Windows from git-scm.com. In the installer choose "Git from the command line and also from 3rd-party software" (PATH). Close and reopen PowerShell, then run git --version. Or use GitHub Code > Download ZIP and extract into the parent folder.'

# .NET SDK 11 + MAUI workload.
$dotnet = Get-Command dotnet.exe -ErrorAction SilentlyContinue
$sdk11 = $false; $maui = $false; $dotnetDetail = 'dotnet not recognized'
if ($dotnet) {
    $sdks = & dotnet --list-sdks 2>$null
    $sdk11 = [bool]($sdks | Where-Object { $_ -match '^11\.' })
    $dotnetDetail = if ($sdks) { ($sdks | Select-Object -Last 1) } else { 'no SDK found' }
    if ($sdk11) {
        $workloads = & dotnet workload list 2>$null
        $maui = [bool]($workloads | Where-Object { $_ -match '^maui\s' })
    }
}
Report $sdk11 '.NET 11 SDK' $dotnetDetail `
    'Install the .NET 11 SDK from dotnet.microsoft.com, reopen PowerShell, run dotnet --list-sdks.'
Report $maui 'MAUI workload' 'needed to build the Android app' `
    'Run: dotnet workload install maui   (needs internet and several GB free).'

# Java / JDK (XA5300 when missing).
. "$PSScriptRoot\PhoneTools.ps1" -CheckOnly
$javaHome = Find-JavaHome
Report ([bool]$javaHome) 'Java JDK' $(if ($javaHome) { $javaHome } else { 'not found (build error XA5300)' }) `
    'Install Microsoft OpenJDK 21, or set JAVA_HOME to your JDK folder. Checked: JAVA_HOME, C/D/E:\AutoNexa-Dev\Java\jdk, Program Files Microsoft/OpenJDK/Eclipse Adoptium.'

# Android SDK + adb.
Report ([bool]$script:adb) 'Android SDK / adb' $(if ($script:adb) { $script:adb } else { 'adb.exe not found' }) `
    'Install Android SDK platform-tools, or set ANDROID_HOME to the SDK folder. Checked: ANDROID_HOME, %LOCALAPPDATA%\Android\Sdk, C/D/E:\AutoNexa-Dev\Android\Sdk.'

# MySQL service + mysql.exe.
$mysqlSvc = Get-Service MySQL80 -ErrorAction SilentlyContinue
Report ([bool]($mysqlSvc -and $mysqlSvc.Status -eq 'Running')) 'MySQL80 service' `
    $(if ($mysqlSvc) { $mysqlSvc.Status } else { 'service not found' }) `
    'Install MySQL Server 8.0, then start it: services.msc > MySQL80 > Start (or net start MySQL80 in Administrator PowerShell).'
$mysqlExe = 'C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe'
Report (Test-Path $mysqlExe) 'mysql.exe' $mysqlExe `
    'Install MySQL Server 8.0 in the default Program Files location. mysql.exe is not in PATH; scripts use the full path.'

# Disk free space on the repo drive and C drive.
foreach ($drive in @((Split-Path $PSScriptRoot -Qualifier), 'C:') | Select-Object -Unique) {
    $disk = Get-PSDrive ($drive.TrimEnd(':')) -ErrorAction SilentlyContinue
    if ($disk) {
        $freeGb = [math]::Round($disk.Free / 1GB, 1)
        Report ($disk.Free -gt 10GB) "Free space $drive" "$freeGb GB free" `
            'Android build + NuGet cache need many GB. Clone to a short path on a drive with space, for example E:\AutoNexa_Updated. You can redirect the cache: $env:NUGET_PACKAGES="E:\AutoNexa-Dev\nuget"; $env:TEMP="E:\AutoNexa-Dev\temp"; $env:TMP=$env:TEMP (same window, before build).'
    }
}

# Internet for NuGet (NU1301 when offline). Short check only.
$netOk = $false
try {
    $netOk = Test-NetConnection api.nuget.org -Port 443 -InformationLevel Quiet -WarningAction SilentlyContinue
} catch { $netOk = $false }
Report $netOk 'Internet (NuGet)' 'api.nuget.org:443' `
    'First build downloads packages. Connect internet and retry. NU1301 means NuGet could not be reached; an offline first build is not possible. Later builds can reuse the local NuGet cache.'

Write-Host ''
Write-Host 'Four passwords - do not mix them:'
Write-Host '  Password 1: MySQL root password (Workbench / schema only)'
Write-Host '  Password 2: autonexa_app project-database password (backend + setup)'
Write-Host '  Password 3: 16-letter Gmail App Password (OTP email only)'
Write-Host '  Password 4: Admin login password (app login only)'
Write-Host ''
if ($script:problems -eq 0) {
    Write-Host 'All checks OK. Next: README step 1 (schema), then .\5-SETUP-TEST-DATA.ps1, then .\1-START-BACKEND.ps1'
} else {
    Write-Host "$($script:problems) problem(s) above. Fix each MISSING line, then run this check again."
}
