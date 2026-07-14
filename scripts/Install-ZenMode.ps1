<#
    Installs ZenMode as a per-user Windows application:
      - Publishes a self-contained Release build (no .NET runtime required on the target machine)
      - Copies it to %LOCALAPPDATA%\Programs\ZenMode
      - Creates Start Menu and Desktop shortcuts
      - Registers an uninstall entry under Windows Settings > Apps > Installed apps

    No administrator rights required. Run from anywhere inside the repo, or pass -RepoRoot.
#>
[CmdletBinding()]
param(
    [string]$RepoRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$SkipDesktopShortcut,
    [switch]$Launch
)

$ErrorActionPreference = "Stop"

$csproj     = Join-Path $RepoRoot "src\ZenMode\ZenMode.csproj"
$installDir = Join-Path $env:LOCALAPPDATA "Programs\ZenMode"
$uninstDir  = Join-Path $env:LOCALAPPDATA "ZenMode-Uninstaller"
$publishOut = Join-Path $env:TEMP "ZenMode-publish"

if (-not (Test-Path $csproj)) { throw "Could not find $csproj - pass -RepoRoot pointing at the ZenMode repo." }

Write-Host "Publishing ZenMode (self-contained, win-x64, Release)..." -ForegroundColor Cyan
if (Test-Path $publishOut) { Remove-Item $publishOut -Recurse -Force }
dotnet publish $csproj -c Release -r win-x64 -p:Platform=x64 `
    -p:SelfContained=true -p:WindowsAppSDKSelfContained=true `
    -o $publishOut
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit $LASTEXITCODE)." }

Write-Host "Installing to $installDir ..." -ForegroundColor Cyan
try {
    Get-Process -Name ZenMode -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction Stop
} catch {
    Write-Host "Note: could not close a running ZenMode instance (access denied) - continuing anyway." -ForegroundColor Yellow
    Write-Host "Close ZenMode manually and rerun this script if file copies below fail." -ForegroundColor Yellow
}
if (Test-Path $installDir) { Remove-Item $installDir -Recurse -Force -ErrorAction SilentlyContinue }
New-Item -ItemType Directory -Force -Path $installDir | Out-Null
Copy-Item "$publishOut\*" $installDir -Recurse -Force

$exePath = Join-Path $installDir "ZenMode.exe"
if (-not (Test-Path $exePath)) { throw "Publish succeeded but ZenMode.exe was not found in $installDir." }

# --- Shortcuts ---------------------------------------------------------
$shell = New-Object -ComObject WScript.Shell

$startMenuDir  = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
$startShortcut = $shell.CreateShortcut((Join-Path $startMenuDir "ZenMode.lnk"))
$startShortcut.TargetPath = $exePath
$startShortcut.WorkingDirectory = $installDir
$startShortcut.IconLocation = $exePath
$startShortcut.Description = "ZenMode - distraction-free focus sessions for Windows"
$startShortcut.Save()
Write-Host "Start Menu shortcut created." -ForegroundColor Green

if (-not $SkipDesktopShortcut) {
    $desktopPath = [Environment]::GetFolderPath("Desktop")
    $desktopShortcut = $shell.CreateShortcut((Join-Path $desktopPath "ZenMode.lnk"))
    $desktopShortcut.TargetPath = $exePath
    $desktopShortcut.WorkingDirectory = $installDir
    $desktopShortcut.IconLocation = $exePath
    $desktopShortcut.Description = "ZenMode - distraction-free focus sessions for Windows"
    $desktopShortcut.Save()
    Write-Host "Desktop shortcut created." -ForegroundColor Green
}

# --- Uninstaller ---------------------------------------------------------
New-Item -ItemType Directory -Force -Path $uninstDir | Out-Null
Copy-Item (Join-Path $PSScriptRoot "Uninstall-ZenMode.ps1") (Join-Path $uninstDir "Uninstall-ZenMode.ps1") -Force

# --- "Installed apps" registration ---------------------------------------------------------
$uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ZenMode"
New-Item -Path $uninstallKey -Force | Out-Null
$sizeKb = [math]::Round((Get-ChildItem $installDir -Recurse | Measure-Object Length -Sum).Sum / 1KB)
Set-ItemProperty $uninstallKey "DisplayName"     "ZenMode"
Set-ItemProperty $uninstallKey "DisplayVersion"  "1.0.0"
Set-ItemProperty $uninstallKey "Publisher"       "ZenMode"
Set-ItemProperty $uninstallKey "InstallLocation" $installDir
Set-ItemProperty $uninstallKey "DisplayIcon"     $exePath
Set-ItemProperty $uninstallKey "UninstallString" "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$uninstDir\Uninstall-ZenMode.ps1`""
Set-ItemProperty $uninstallKey "NoModify"        1 -Type DWord
Set-ItemProperty $uninstallKey "NoRepair"        1 -Type DWord
Set-ItemProperty $uninstallKey "EstimatedSize"   $sizeKb -Type DWord

Write-Host ""
Write-Host "ZenMode installed." -ForegroundColor Green
Write-Host "  App:       $exePath"
Write-Host "  Start Menu: search 'ZenMode'"
Write-Host "  Uninstall:  Settings > Apps > Installed apps > ZenMode"

if ($Launch) {
    Start-Process $exePath
}
