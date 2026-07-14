<#
    Removes a ZenMode installation created by Install-ZenMode.ps1: shortcuts,
    the "Installed apps" entry, and the installed app files, then finally
    removes this uninstaller's own folder.

    User data (%LOCALAPPDATA%\ZenMode - profiles, session history, logs) is
    left untouched so a reinstall picks up where you left off.
#>
$ErrorActionPreference = "SilentlyContinue"

$installDir      = Join-Path $env:LOCALAPPDATA "Programs\ZenMode"
$startShortcut   = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\ZenMode.lnk"
$desktopShortcut = Join-Path ([Environment]::GetFolderPath("Desktop")) "ZenMode.lnk"
$uninstallKey    = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ZenMode"

Write-Host "Removing ZenMode..." -ForegroundColor Cyan

Get-Process -Name ZenMode -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

Remove-Item $startShortcut -Force
Remove-Item $desktopShortcut -Force
Remove-Item $uninstallKey -Recurse -Force
if (Test-Path $installDir) { Remove-Item $installDir -Recurse -Force }

Write-Host "ZenMode removed. Your profiles and session history were kept at:" -ForegroundColor Green
Write-Host "  $env:LOCALAPPDATA\ZenMode" -ForegroundColor DarkGray
Write-Host "Delete that folder too for a completely clean removal." -ForegroundColor DarkGray

# Self-delete: this script's own folder can't remove itself while running,
# so a detached helper waits a moment then cleans up after this process exits.
$uninstDir = $PSScriptRoot
Start-Process powershell -WindowStyle Hidden -ArgumentList @(
    "-NoProfile", "-Command",
    "Start-Sleep -Milliseconds 800; Remove-Item -LiteralPath '$uninstDir' -Recurse -Force -ErrorAction SilentlyContinue"
)
