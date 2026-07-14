# ZenMode — Architecture

## Overview

ZenMode follows a clean, layered MVVM architecture. Every system integration lives behind an interface in `Services/Interfaces`, registered in the DI container (`App.ConfigureServices`), and consumed by viewmodels that know nothing about Win32.

```
┌─────────────────────────────────────────────────────────┐
│  Views (WinUI 3 XAML)      Dashboard / Profiles / …     │
│    │ x:Bind                                              │
│  ViewModels (CommunityToolkit.Mvvm)                      │
│    │ interfaces only                                     │
│  Services                                                │
│    ├─ FocusSessionService   ← orchestrator               │
│    ├─ ProcessService        ← WM_CLOSE, priorities, NtSuspendProcess
│    ├─ HostsFileService      ← website blocking           │
│    ├─ PowerPlanService      ← powrprof.dll               │
│    ├─ NotificationService   ← registry DND + AppNotification toasts
│    ├─ WorkspaceService      ← launching, window placement│
│    ├─ SystemMonitorService  ← perf counters, WMI, Win32  │
│    ├─ AnalyticsService      ← SQLite persistence         │
│    ├─ AppDetectionService   ← IDE / distraction watcher  │
│    ├─ InterruptionTracker   ← SetWinEventHook foreground │
│    └─ BreakReminderService  ← toast cadence              │
│  Helpers                                                 │
│    ├─ NativeMethods         ← all P/Invoke in one place  │
│    ├─ ProcessGuard          ← safety gate                │
│    └─ AdminHelper           ← elevation                  │
│  Storage: SQLite (WAL) + JSON snapshot + rolling logs    │
└─────────────────────────────────────────────────────────┘
```

## The session lifecycle

`FocusSessionService` is the only component allowed to mutate system state, and it does so in a strict pattern:

```
capture old value → record in SystemSnapshot → flush snapshot to disk → apply change
```

**Start order:** startup script → close apps → block websites → DND → power plan → priorities → launch workspace.
**End order (restore):** notifications → hosts → power → priorities → resume suspended → relaunch closed apps → ending script.

Restore steps are individually fault-isolated (`Try`/`TryAsync`): one failed step never prevents the others.

### Crash recovery

The snapshot (`active-session-snapshot.json`) is written with a temp-file + atomic move after **every** mutation. Recovery triggers in three places:

1. **Session end** — normal path, snapshot deleted afterwards.
2. **Unhandled exception** — `App.OnUnhandledException` marks the exception handled long enough to run `EndAsync()`.
3. **Next startup** — `RecoverOrphanedSessionAsync()` finds a leftover snapshot (crash, power loss, kill) and restores it before the window even opens.

## Key Windows integrations

| Concern | Mechanism | Why this choice |
|---|---|---|
| Close apps | `EnumWindows` + `PostMessage(WM_CLOSE)` → `CloseMainWindow()` → (only on user confirmation) `Kill(entireProcessTree)` | Identical to the user clicking ✕ — apps get their save prompts. Dirty-title heuristics (`*`, `●`) short-circuit to a confirmation dialog. |
| Website blocking | Hosts file with `# === ZenMode BLOCK BEGIN/END ===` markers, `0.0.0.0` sinkhole, `DnsFlushResolverCache` | Marker section is removable atomically and survives concurrent user edits elsewhere in the file. WFP was considered but requires a driver-level callout or complex filter lifetime management; hosts is transparent, auditable and trivially restorable. |
| Do Not Disturb | `HKCU\...\PushNotifications\ToastEnabled` + per-app `Notifications\Settings\<AppId>\Enabled` | The same values the Windows Settings app writes; prior values snapshotted (including *absent*, restored via value deletion). |
| Power plans | `PowerGetActiveScheme` / `PowerSetActiveScheme` / `PowerEnumerate` / `PowerDuplicateScheme` | Duplication materialises Ultimate Performance on Home/Pro where it's hidden. |
| CPU optimisation | `Process.PriorityClass` / `ProcessorAffinity`, `NtSuspendProcess` for opt-in suspension | Undo records keyed by *pid + process name* to survive pid recycling. |
| Interruption tracking | `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` | Lightweight, no elevation, no ETW session management; fires only during active sessions. |
| Telemetry | Performance counters (CPU, disk, network, GPU Engine), `GlobalMemoryStatusEx`, `GetSystemPowerStatus`, WMI `MSAcpi_ThermalZoneTemperature` | 1 Hz sampling, 2-minute rolling window; every source degrades gracefully when absent. |
| Tray icon | Raw `Shell_NotifyIcon` + `SetWindowSubclass` message hook | Zero third-party dependencies; the subclass delegate is held in a field to keep the GC away from native callbacks. |
| Startup | HKCU Run key (unelevated) or `schtasks` logon task at highest run level (elevated) | Elevated startup without a UAC prompt at logon. |

## Safety model — `ProcessGuard`

A process may be closed/suspended/re-prioritised **only if all of these pass**:

1. Not in the protected-name set (kernel, session infrastructure, shell, Defender, audio, …, and ZenMode itself)
2. Not in session 0 (services)
3. Executable not under `%WINDIR%`
4. Kernel critical-process flag (`IsProcessCritical`) not set
5. Any evaluation error ⇒ **not safe** (fail closed)

## Data model (SQLite, WAL)

- `profiles(id, name, json, created_at, updated_at)` — profile stored as a JSON document; schema-flexible, no migration churn as profiles grow options.
- `sessions(...)` + `session_events(...)` — analytics source of truth.
- `interruptions(date, process_name, count)` — feeds "X interrupted you N times this week".
- `app_launch_pairs(first_app, second_app, count)` — feeds "you usually open Docker after VS Code".
- `window_placements(exe, json)` — `WINDOWPLACEMENT` per executable for workspace restoration.
- `settings(key, value)` — app settings as a JSON document.

## Threading

- All timers (`SystemMonitorService`, `AppDetectionService`, `BreakReminderService`) run on thread-pool threads; UI-bound events are marshalled with `DispatcherQueue.TryEnqueue` at the viewmodel boundary.
- `SetWinEventHook` is installed from the UI thread (which owns a message pump, a requirement for `WINEVENT_OUTOFCONTEXT` delivery).
- SQLite access uses short-lived connections in WAL mode — safe for concurrent reads with the single-writer usage pattern here.

## Extension points

- **ETW**: `InterruptionTrackerService` isolates "who stole focus" behind an event; swapping the WinEvent hook for a `Microsoft.Diagnostics.Tracing.TraceEvent` kernel session (process start/stop, network per-process) requires no changes above the service layer.
- **WFP**: `IHostsFileService` is the only consumer-facing blocking contract; a Windows Filtering Platform implementation can be dropped in behind the same interface.
- **Auto-update**: `AutoUpdateCheck` setting is wired; plug a release-feed checker into `App.OnLaunched`.
