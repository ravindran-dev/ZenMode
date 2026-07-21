using System.Text.Json;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

/// <summary>
/// Orchestrates every subsystem when Focus Mode starts and ends.
///
/// Crash safety: before any system state is modified, the change is recorded in
/// a <see cref="SystemSnapshot"/> that is flushed to disk after every mutation.
/// If ZenMode crashes (or the machine loses power) mid-session, the snapshot is
/// found on the next launch and <see cref="RecoverOrphanedSessionAsync"/> puts
/// everything back.
/// </summary>
public sealed class FocusSessionService : IFocusSessionService
{
    private readonly IProcessService _processes;
    private readonly IHostsFileService _hosts;
    private readonly IPowerPlanService _power;
    private readonly INotificationService _notifications;
    private readonly IWorkspaceService _workspace;
    private readonly IAnalyticsService _analytics;
    private readonly ISystemMonitorService _monitor;
    private readonly ILogService _log;

    private readonly string _snapshotPath;
    private SystemSnapshot? _snapshot;
    private double _cpuBaselinePercent;

    public FocusSessionState State { get; private set; } = FocusSessionState.Idle;
    public FocusSession? CurrentSession { get; private set; }
    public FocusProfile? ActiveProfile { get; private set; }
    public DateTime? SessionStartedLocal { get; private set; }

    public event EventHandler<FocusSessionState>? StateChanged;
    public event EventHandler<SessionProgress>? Progress;
    public event EventHandler<SessionEvent>? SessionEventLogged;

    public FocusSessionService(
        IProcessService processes,
        IHostsFileService hosts,
        IPowerPlanService power,
        INotificationService notifications,
        IWorkspaceService workspace,
        IAnalyticsService analytics,
        ISystemMonitorService monitor,
        ILogService log)
    {
        _processes = processes;
        _hosts = hosts;
        _power = power;
        _notifications = notifications;
        _workspace = workspace;
        _analytics = analytics;
        _monitor = monitor;
        _log = log;

        _snapshotPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ZenMode", "active-session-snapshot.json");
    }

    // ==================================================================
    // START
    // ==================================================================

    public async Task<List<CloseResult>> StartAsync(FocusProfile profile)
    {
        if (State != FocusSessionState.Idle)
            throw new InvalidOperationException("A focus session is already active.");

        SetState(FocusSessionState.Starting);
        _log.Info($"Starting focus session with profile '{profile.Name}'.");

        ActiveProfile = profile;
        _cpuBaselinePercent = _monitor.Latest?.CpuUsagePercent ?? 0;

        CurrentSession = new FocusSession
        {
            ProfileId = profile.Id,
            ProfileName = profile.Name,
            StartTimeUtc = DateTime.UtcNow,
            PlannedMinutes = profile.PlannedMinutes
        };
        await _analytics.BeginSessionAsync(CurrentSession);
        SessionStartedLocal = DateTime.Now;

        _snapshot = new SystemSnapshot { SessionId = CurrentSession.Id };
        await PersistSnapshotAsync();

        var skipped = new List<CloseResult>();
        try
        {
            // 1. Startup script -------------------------------------------------
            Report("Running startup script…", 5);
            if (!string.IsNullOrWhiteSpace(profile.StartupScript))
            {
                await _workspace.RunScriptAsync(profile.StartupScript, "startup");
                await LogEventAsync(SessionEventType.ScriptExecuted, profile.StartupScript);
            }

            // 2. Close distracting apps ----------------------------------------
            Report("Closing distracting apps…", 15);
            foreach (var app in profile.AppsToClose)
            {
                var result = await _processes.CloseGracefullyAsync(app);
                switch (result.Outcome)
                {
                    case CloseOutcome.Closed when result.Record is not null:
                        _snapshot.ClosedApps.Add(result.Record);
                        CurrentSession.AppsClosed++;
                        await LogEventAsync(SessionEventType.AppClosed, app.Name);
                        await PersistSnapshotAsync();
                        break;
                    case CloseOutcome.SkippedUnsavedWork:
                        skipped.Add(result);
                        await LogEventAsync(SessionEventType.AppCloseSkippedUnsavedWork, app.Name);
                        break;
                }
            }

            // 3. Block websites --------------------------------------------------
            Report("Blocking distracting websites…", 35);
            if (profile.BlockedWebsites.Count > 0)
            {
                if (_hosts.CanModifyHostsFile)
                {
                    _snapshot.HostsBackupPath = await _hosts.BlockAsync(profile.BlockedWebsites);
                    CurrentSession.WebsitesBlocked = profile.BlockedWebsites.Count;
                    await PersistSnapshotAsync();
                    foreach (var site in profile.BlockedWebsites)
                        await LogEventAsync(SessionEventType.WebsiteBlocked, site);
                }
                else
                {
                    _log.Warn("Hosts file not writable (not elevated) — website blocking skipped.");
                    await LogEventAsync(SessionEventType.Error, "Website blocking requires administrator mode.");
                }
            }

            // 4. Do Not Disturb ---------------------------------------------------
            Report("Enabling Do Not Disturb…", 50);
            if (profile.EnableDoNotDisturb)
            {
                _notifications.EnterDoNotDisturb(_snapshot, profile.MutedNotificationApps);
                await PersistSnapshotAsync();
                await LogEventAsync(SessionEventType.NotificationMuted, "Do Not Disturb enabled");
            }

            // 5. Power plan ---------------------------------------------------------
            Report("Optimising power plan…", 60);
            if (profile.PowerPlan is "HighPerformance" or "UltimatePerformance")
            {
                _snapshot.PreviousPowerScheme = _power.ActivatePlan(profile.PowerPlan);
                await PersistSnapshotAsync();
                await LogEventAsync(SessionEventType.PowerPlanChanged, profile.PowerPlan);
            }

            // 6. CPU optimisation ------------------------------------------------
            Report("Optimising background processes…", 70);
            if (profile.ReduceBackgroundPriority)
            {
                var foreground = profile.AppsToLaunch
                    .Select(a => string.IsNullOrWhiteSpace(a.ProcessName)
                        ? Path.GetFileNameWithoutExtension(a.ExecutablePath)
                        : a.ProcessName)
                    .Where(n => !string.IsNullOrEmpty(n))
                    .ToList();
                _snapshot.PriorityChanges = _processes.ReduceBackgroundPriority(foreground, profile.LimitBackgroundAffinity);
                await PersistSnapshotAsync();
                await LogEventAsync(SessionEventType.PriorityReduced, $"{_snapshot.PriorityChanges.Count} processes");
            }

            // 7. Launch workspace ---------------------------------------------------
            Report("Launching your workspace…", 85);
            var launched = await _workspace.LaunchWorkspaceAsync(profile.AppsToLaunch, profile.RestoreWindowPositions);
            foreach (var name in launched)
                await LogEventAsync(SessionEventType.AppLaunched, name);

            Report("Focus Mode active", 100);
            SetState(FocusSessionState.Active);
            await LogEventAsync(SessionEventType.SessionStarted, profile.Name);
            return skipped;
        }
        catch (Exception ex)
        {
            // Anything already changed is rolled back so a failed start never
            // leaves the machine half-modified.
            _log.Error("Focus session start failed — rolling back.", ex);
            await RestoreSystemAsync();

            // Close out the analytics row so it doesn't sit as a permanently
            // "active" session, and drop the crash-recovery snapshot now that
            // its changes have already been undone above.
            if (CurrentSession is not null)
            {
                CurrentSession.EndTimeUtc = DateTime.UtcNow;
                await _analytics.CompleteSessionAsync(CurrentSession);
            }
            DeleteSnapshotFile();

            _snapshot = null;
            CurrentSession = null;
            ActiveProfile = null;
            SessionStartedLocal = null;
            SetState(FocusSessionState.Idle);
            throw;
        }
    }

    public async Task ForceCloseAsync(IEnumerable<ManagedApp> apps)
    {
        if (_snapshot is null || CurrentSession is null) return;
        foreach (var app in apps)
        {
            var result = await _processes.CloseGracefullyAsync(app, force: true);
            if (result.Outcome == CloseOutcome.Closed && result.Record is not null)
            {
                _snapshot.ClosedApps.Add(result.Record);
                CurrentSession.AppsClosed++;
                await LogEventAsync(SessionEventType.AppClosed, $"{app.Name} (forced)");
                await PersistSnapshotAsync();
            }
        }
    }

    // ==================================================================
    // END
    // ==================================================================

    public async Task EndAsync()
    {
        if (State != FocusSessionState.Active || CurrentSession is null || ActiveProfile is null)
            return;

        SetState(FocusSessionState.Ending);
        _log.Info("Ending focus session.");

        try
        {
            // Estimate savings before we undo the optimisations.
            double currentCpu = _monitor.Latest?.CpuUsagePercent ?? 0;
            CurrentSession.CpuSavedPercent = Math.Max(0, Math.Round(_cpuBaselinePercent - currentCpu, 1));
            CurrentSession.EstimatedBatterySavedPercent =
                Math.Round(CurrentSession.CpuSavedPercent * CurrentSession.Duration.TotalHours * 0.4, 1);

            // Remember workspace window layout for next time.
            if (ActiveProfile.RestoreWindowPositions)
            {
                var names = ActiveProfile.AppsToLaunch
                    .Select(a => string.IsNullOrWhiteSpace(a.ProcessName)
                        ? Path.GetFileNameWithoutExtension(a.ExecutablePath)
                        : a.ProcessName)
                    .Where(n => !string.IsNullOrEmpty(n));
                await _workspace.CaptureWindowPlacementsAsync(names);
            }

            Report("Restoring your system…", 30);
            await RestoreSystemAsync();

            Report("Reopening closed apps…", 70);
            if (ActiveProfile.RestoreClosedAppsOnEnd && _snapshot is not null)
                await _workspace.RelaunchClosedAppsAsync(_snapshot.ClosedApps);

            if (!string.IsNullOrWhiteSpace(ActiveProfile.EndingScript))
            {
                await _workspace.RunScriptAsync(ActiveProfile.EndingScript, "ending");
                await LogEventAsync(SessionEventType.ScriptExecuted, ActiveProfile.EndingScript);
            }

            CurrentSession.EndTimeUtc = DateTime.UtcNow;
            await LogEventAsync(SessionEventType.SessionEnded, ActiveProfile.Name);
            await _analytics.CompleteSessionAsync(CurrentSession);

            Report("Session complete", 100);
        }
        finally
        {
            DeleteSnapshotFile();
            _snapshot = null;
            CurrentSession = null;
            ActiveProfile = null;
            SessionStartedLocal = null;
            SetState(FocusSessionState.Idle);
        }
    }

    // ==================================================================
    // RESTORE / CRASH RECOVERY
    // ==================================================================

    public async Task<bool> RecoverOrphanedSessionAsync()
    {
        if (!File.Exists(_snapshotPath)) return false;

        try
        {
            _log.Warn("Orphaned session snapshot found — a previous session did not end cleanly. Restoring.");
            _snapshot = JsonSerializer.Deserialize<SystemSnapshot>(await File.ReadAllTextAsync(_snapshotPath));
            if (_snapshot is null)
            {
                DeleteSnapshotFile();
                return false;
            }

            await RestoreSystemAsync();
            DeleteSnapshotFile();
            _snapshot = null;
            _log.Info("Orphaned session restored successfully.");
            return true;
        }
        catch (Exception ex)
        {
            _log.Error("Failed to recover orphaned session.", ex);
            return false;
        }
    }

    /// <summary>Undoes every change recorded in the snapshot. Each step is isolated: one failure never blocks the rest.</summary>
    private async Task RestoreSystemAsync()
    {
        if (_snapshot is null) return;

        // Notifications first — the user should see the world again immediately.
        Try(() => _notifications.ExitDoNotDisturb(_snapshot), "restore notifications");

        // Hosts file / website blocking.
        await TryAsync(_hosts.UnblockAllAsync, "restore hosts file");

        // Power plan.
        if (_snapshot.PreviousPowerScheme is Guid prev)
            Try(() => _power.ActivateScheme(prev), "restore power plan");

        // Process priorities and affinities.
        Try(() => _processes.RestorePriority(_snapshot.PriorityChanges), "restore process priorities");

        // Suspended processes.
        foreach (var pid in _snapshot.SuspendedProcessIds)
            Try(() => _processes.ResumeProcess(pid), $"resume pid {pid}");

        if (CurrentSession is not null)
            await LogEventAsync(SessionEventType.RestoreCompleted, "System state restored");
    }

    public void RecordInterruptionPrevented(string source)
    {
        if (State != FocusSessionState.Active || CurrentSession is null) return;
        CurrentSession.InterruptionsPrevented++;
        _ = _analytics.RecordInterruptionAsync(source);
        _ = LogEventAsync(SessionEventType.InterruptionPrevented, source);
    }

    // ==================================================================
    // Plumbing
    // ==================================================================

    private async Task PersistSnapshotAsync()
    {
        if (_snapshot is null) return;
        string tmp = _snapshotPath + ".tmp";
        await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(_snapshot, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(tmp, _snapshotPath, overwrite: true);
    }

    private void DeleteSnapshotFile()
    {
        try { if (File.Exists(_snapshotPath)) File.Delete(_snapshotPath); }
        catch (Exception ex) { _log.Error("Could not delete snapshot file.", ex); }
    }

    private async Task LogEventAsync(SessionEventType type, string detail)
    {
        var evt = new SessionEvent
        {
            SessionId = CurrentSession?.Id ?? 0,
            Type = type,
            Detail = detail
        };
        if (evt.SessionId != 0)
            await _analytics.LogEventAsync(evt);
        SessionEventLogged?.Invoke(this, evt);
    }

    private void SetState(FocusSessionState state)
    {
        State = state;
        StateChanged?.Invoke(this, state);
    }

    private void Report(string step, double percent) =>
        Progress?.Invoke(this, new SessionProgress(step, percent));

    private void Try(Action action, string description)
    {
        try { action(); }
        catch (Exception ex) { _log.Error($"Restore step failed: {description}", ex); }
    }

    private async Task TryAsync(Func<Task> action, string description)
    {
        try { await action(); }
        catch (Exception ex) { _log.Error($"Restore step failed: {description}", ex); }
    }
}
