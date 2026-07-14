using ZenMode.Models;

namespace ZenMode.Services.Interfaces;

/// <summary>Result of an attempt to gracefully close one application.</summary>
public record CloseResult(string ProcessName, CloseOutcome Outcome, ClosedAppRecord? Record);

public enum CloseOutcome
{
    Closed,
    NotRunning,
    SkippedUnsavedWork,
    SkippedProtected,
    Failed
}

/// <summary>
/// All process manipulation: graceful close with unsaved-work protection,
/// priority / affinity changes and safe suspension. Every operation consults
/// <see cref="Helpers.ProcessGuard"/> first.
/// </summary>
public interface IProcessService
{
    Task<List<ProcessInfo>> GetRunningProcessesAsync();

    /// <summary>
    /// Sends WM_CLOSE to the app's windows and waits. Never force-kills a
    /// process whose title carries unsaved-work markers unless <paramref name="force"/> is set.
    /// </summary>
    Task<CloseResult> CloseGracefullyAsync(ManagedApp app, bool force = false);

    /// <summary>Lower priority (and optionally affinity) of background processes. Returns undo records.</summary>
    List<PriorityChangeRecord> ReduceBackgroundPriority(IReadOnlyCollection<string> foregroundProcessNames, bool limitAffinity);

    void RestorePriority(IEnumerable<PriorityChangeRecord> records);

    /// <summary>Suspends a process via NtSuspendProcess after guard checks. Returns true on success.</summary>
    bool SuspendProcess(int processId);
    bool ResumeProcess(int processId);

    bool IsProcessRunning(string processName);
}
