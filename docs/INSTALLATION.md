# ZenMode — Installation & Build Guide

## Prerequisites

| Requirement | Notes |
|---|---|
| **Windows 10 1809+ or Windows 11** | Windows 11 recommended (Mica backdrop, full Fluent visuals) |
| **.NET 8 SDK** | <https://dotnet.microsoft.com/download/dotnet/8.0> — verify with `dotnet --version` |
| **Visual Studio 2022 17.8+** *(recommended)* | Workload: **Windows application development** (installs the Windows App SDK tooling) |
| **Windows SDK 10.0.19041+** | Installed automatically with the VS workload |

> The machine this repo was generated on did **not** have the .NET SDK installed. Install it first — everything below assumes `dotnet` is on PATH.

## Building

### With Visual Studio (recommended)

1. Open `ZenMode.sln`.
2. Set the platform to **x64** (or ARM64 on ARM devices).
3. Press **F5**. The project is configured as *unpackaged* (`WindowsPackageType=None`) with a self-contained Windows App SDK, so no MSIX deployment or certificate is needed.

### With the CLI

```powershell
dotnet restore src/ZenMode/ZenMode.csproj
dotnet build   src/ZenMode/ZenMode.csproj -c Release -p:Platform=x64
dotnet run     --project src/ZenMode/ZenMode.csproj -p:Platform=x64
```

## Installing as a Windows app

`scripts/Install-ZenMode.ps1` turns a checkout into a real per-user install: it publishes a
self-contained Release build (the target machine does **not** need the .NET runtime), copies it to
`%LOCALAPPDATA%\Programs\ZenMode`, creates Start Menu and Desktop shortcuts, and registers an
uninstall entry under **Settings > Apps > Installed apps**. No administrator rights required.

```powershell
powershell -ExecutionPolicy Bypass -File scripts\Install-ZenMode.ps1 -Launch
```

- `-Launch` starts ZenMode immediately after installing.
- `-SkipDesktopShortcut` skips the desktop icon and only creates the Start Menu entry.

To uninstall, use **Settings > Apps > Installed apps > ZenMode > Uninstall**, or run
`%LOCALAPPDATA%\ZenMode-Uninstaller\Uninstall-ZenMode.ps1` directly. Your profiles and session
history in `%LOCALAPPDATA%\ZenMode` are kept so a reinstall picks up where you left off; delete
that folder too for a fully clean removal.

### Publishing a distributable folder

```powershell
dotnet publish src/ZenMode/ZenMode.csproj -c Release -r win-x64 `
  -p:Platform=x64 -p:WindowsAppSDKSelfContained=true -p:SelfContained=true
```

The output under `bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\` is fully portable — copy it anywhere and run `ZenMode.exe`.

## First run

1. Launch `ZenMode.exe`. Four default profiles (Coding, Studying, Presentation, Office Work) are seeded into the local SQLite database on first start.
2. Open **Focus Profiles**, pick *Coding*, and adjust the launch list (e.g. point the VS Code entry at your `code` command and set your project folder).
3. Back on the **Dashboard**, choose the profile and press **Start Focus**.

## Administrator mode

ZenMode always runs elevated (`app.manifest` requests `requireAdministrator`), because two core
features need it:

- **Website blocking** — writes `C:\Windows\System32\drivers\etc\hosts`
- **Ultimate Performance duplication** — `PowerDuplicateScheme` needs admin on most systems

Windows shows a UAC consent prompt once at launch rather than the app asking mid-session. Enabling
*Run at startup* registers a Task Scheduler logon task (`ZenMode Startup`, highest run level) instead
of the HKCU Run key, so autostart launches elevated **without** re-prompting UAC at every logon.

If you'd rather not see a UAC prompt on every manual launch, change
`<requestedExecutionLevel level="requireAdministrator" .../>` back to `level="asInvoker"` in
`src/ZenMode/app.manifest` and rebuild — the in-app **Restart as administrator** button (Settings,
Website Blocking) still works as a fallback for when elevation is needed.

## Where ZenMode keeps its data

| Path | Contents |
|---|---|
| `%LOCALAPPDATA%\ZenMode\zenmode.db` | Profiles, sessions, analytics, settings (SQLite, WAL mode) |
| `%LOCALAPPDATA%\ZenMode\logs\` | Rolling daily logs, 14-day retention |
| `%LOCALAPPDATA%\ZenMode\hosts-backups\` | Timestamped hosts-file backups taken before every block |
| `%LOCALAPPDATA%\ZenMode\active-session-snapshot.json` | Crash-recovery journal; exists only while a session is active |

## Uninstalling / manual restore

ZenMode restores everything automatically, but if you ever need to undo by hand:

1. **Hosts file** — delete the section between `# === ZenMode BLOCK BEGIN` and `# === ZenMode BLOCK END` in `C:\Windows\System32\drivers\etc\hosts` (or copy back the newest file from `hosts-backups`), then run `ipconfig /flushdns`.
2. **Notifications** — Settings ▸ System ▸ Notifications (the toggles ZenMode flips are the same ones shown there).
3. **Power plan** — `powercfg /setactive SCHEME_BALANCED`.
4. Delete `%LOCALAPPDATA%\ZenMode` and the `ZenMode Startup` scheduled task / `ZenMode` Run-key entry if present.

## Troubleshooting

- **UAC prompt on every launch** — expected: the app manifest requests `requireAdministrator` (see *Administrator mode* above) because website blocking and power-plan switching need it.
- **No GPU/temperature readings** — GPU needs WDDM 2.x performance counters; temperature needs an ACPI thermal zone exposed via WMI. Both degrade gracefully to "N/A".
- **Toasts don't appear** — check Windows Focus Assist isn't blocking ZenMode itself, and that notifications are enabled for ZenMode in Settings.
- **Build error `WindowsAppSDK ... requires a RuntimeIdentifier`** — pass `-p:Platform=x64` (the solution configurations already do this in VS).
