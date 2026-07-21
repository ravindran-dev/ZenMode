# ZenMode

**A system-level workspace manager that transforms Windows into a distraction-free development environment — and restores everything exactly the way it was when you're done.**

ZenMode is not a timer app. It operates at the Windows-internals level: it closes distracting applications (protecting unsaved work), blocks websites through the hosts file, mutes notifications through the same registry surface the Settings app uses, switches power plans through `powrprof.dll`, demotes background process priorities, launches your development workspace, and journals every change to a crash-safe snapshot so the machine can always be put back.

Built with **.NET 8, WinUI 3 (Windows App SDK), MVVM, SQLite, and direct Win32/NT P/Invoke** — styled after Windows Settings / PowerToys with Mica, rounded corners, and light/dark theming.

---

## One-click Focus Mode

Press **Start Focus** and ZenMode automatically:

1. Runs your profile's startup script
2. Gracefully closes distracting apps (Discord, Steam, Spotify, …) — apps with unsaved-work markers are **never** force-closed without confirmation
3. Blocks distracting websites (YouTube, Instagram, Reddit, X, Twitch, …) via the hosts file, with a timestamped backup and instant DNS flush
4. Enables Do Not Disturb and mutes selected apps (Teams, Discord)
5. Switches to High Performance / Ultimate Performance power plan
6. Demotes the priority (and optionally the CPU affinity) of background processes — never system-critical ones
7. Launches your workspace: IDEs, terminal, Docker, browser, project folder — restoring window positions from the previous session

Press **End Focus** and everything is restored: hosts file, notification settings, power plan, process priorities, and the apps that were closed are reopened.

## Feature overview

| Area | What it does |
|---|---|
| **Focus Profiles** | Unlimited named profiles (Coding, Studying, Presentation, …), each with launch/close lists, block lists, CPU/power/notification policy, and startup/ending scripts. Import/export as JSON. |
| **Website Blocking** | Hosts-file based, section-marked, atomically removable, DNS cache flushed via `DnsFlushResolverCache`. Manual block/unblock page included. |
| **Notification Control** | Global toast switch + per-app muting via the `PushNotifications` / `Notifications\Settings` registry keys, with prior values snapshotted and restored. |
| **CPU Optimisation** | Priority demotion, optional affinity limiting, and safe suspension via `NtSuspendProcess` — all gated by a multi-layer `ProcessGuard` (protected name list, session-0 check, `%WINDIR%` check, kernel critical-process flag). |
| **Power Optimisation** | `PowerGetActiveScheme` / `PowerSetActiveScheme` / `PowerDuplicateScheme` — creates Ultimate Performance by duplication when hidden on the current edition. |
| **Resource Dashboard** | Live CPU / RAM / disk / GPU / temperature / battery / network cards and 60-second sparkline charts (1 Hz sampling via performance counters, `GlobalMemoryStatusEx`, `GetSystemPowerStatus`, WMI thermal zone). |
| **Session Analytics** | SQLite-backed history: focus time, apps closed, websites blocked, interruptions prevented, CPU/battery saved, 14-day bar chart, top interrupters. |
| **Intelligent Suggestions** | "Discord has interrupted you 19 times this week", memory-hog detection, app-launch-pair patterns — with one-tap profile improvements. |
| **Auto Focus** | Detects VS Code / Visual Studio / Cursor / JetBrains IDE launches and offers "Start Coding Focus?" via toast. |
| **Break Reminders** | 25 / 50 / 90-minute cadence with rotating stretch / water / walk suggestions. |
| **Smart App Detection** | Categorises running processes (games, social, media, streaming) and offers to close them mid-session. |
| **Crash Recovery** | Every system change is journaled to `active-session-snapshot.json` *before* it is made. If ZenMode crashes or the PC loses power, the next launch restores everything automatically. |
| **Tray + Startup** | Minimize/close to tray (raw `Shell_NotifyIcon`, no third-party packages), run-at-startup via Run key or elevated Task Scheduler task. |

## Safety guarantees

- **System-critical processes are never touched.** `ProcessGuard` checks a protected-name list, session 0, the Windows directory, and the kernel's critical-process flag — a process must pass *all* checks.
- **Unsaved work is protected.** Apps are closed with `WM_CLOSE` (the same as clicking ✕) and given time to prompt; dirty-document title markers (`*`, `●`) trigger a user confirmation dialog instead of a kill.
- **Everything is restored.** All mutations are recorded in a disk-persisted snapshot before they happen; restore runs on session end, on unexpected exit, and on next startup after a crash.
- **Errors are logged locally** to `%LOCALAPPDATA%\ZenMode\logs` with 14-day retention. No data leaves the machine.

## Getting started

ZenMode is open source on GitHub: **<https://github.com/ravindran-dev/ZenMode>**. Anyone can clone this
repository and install or build it themselves from the sources here — no separate installer download
is needed.

See **[docs/INSTALLATION.md](docs/INSTALLATION.md)** for prerequisites and full details, and
**[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)** for the technical design.

### Install as a Windows app (recommended)

```powershell
git clone https://github.com/ravindran-dev/ZenMode.git
cd ZenMode
powershell -ExecutionPolicy Bypass -File scripts\Install-ZenMode.ps1 -Launch
```

`scripts/Install-ZenMode.ps1` publishes a self-contained Release build (the target machine doesn't
need the .NET runtime installed), copies it to `%LOCALAPPDATA%\Programs\ZenMode`, and creates Start
Menu and Desktop shortcuts plus a proper entry under **Settings > Apps > Installed apps** — the same
mechanism used to install it on the original build machine. Run
`scripts\Uninstall-ZenMode.ps1` (or use Settings > Apps) to remove it again.

### Build and run from source

```powershell
# Requires .NET 8 SDK + Windows App SDK workload
git clone https://github.com/ravindran-dev/ZenMode.git
cd ZenMode
dotnet build src/ZenMode/ZenMode.csproj -p:Platform=x64
dotnet run --project src/ZenMode/ZenMode.csproj -p:Platform=x64
```

> **Administrator mode:** ZenMode always runs elevated (`app.manifest` requests `requireAdministrator`)
> since website blocking and power-plan switching both need it — Windows prompts for consent once at
> launch rather than the app asking mid-session.

## Project layout

```
src/ZenMode/
├── Models/          Domain objects (profiles, sessions, snapshots, metrics)
├── Services/        All system integration, one service per concern
│   └── Interfaces/  Contracts consumed by viewmodels (DI-registered)
├── ViewModels/      MVVM layer (CommunityToolkit.Mvvm source generators)
├── Views/           WinUI 3 pages (Dashboard, Profiles, Applications, …)
├── Controls/        Reusable Fluent controls (MetricCard, Sparkline, BarChart)
├── Converters/      XAML value converters
└── Helpers/         NativeMethods (P/Invoke), ProcessGuard, AdminHelper
```

## License

MIT.
