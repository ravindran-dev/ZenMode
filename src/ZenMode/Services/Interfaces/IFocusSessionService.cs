using ZenMode.Models;

namespace ZenMode.Services.Interfaces;

public enum FocusSessionState { Idle, Starting, Active, Ending }

/// <summary>Progress callback used to drive the start/stop UI.</summary>
public record SessionProgress(string Step, double Percent);

/// <summary>
/// The heart of ZenMode: orchestrates every subsystem to enter and leave Focus
/// Mode, owns the crash-recovery snapshot, and raises state events for the UI.
/// </summary>
public interface IFocusSessionService
{
    FocusSessionState State { get; }
    FocusSession? CurrentSession { get; }
    FocusProfile? ActiveProfile { get; }
    DateTime? SessionStartedLocal { get; }

    event EventHandler<FocusSessionState>? StateChanged;
    event EventHandler<SessionProgress>? Progress;
    event EventHandler<SessionEvent>? SessionEventLogged;

    /// <summary>
    /// Enters Focus Mode with the given profile. Returns apps that were skipped
    /// because of unsaved work so the UI can ask the user what to do.
    /// </summary>
    Task<List<CloseResult>> StartAsync(FocusProfile profile);

    /// <summary>Force-closes the apps previously skipped for unsaved work (user confirmed).</summary>
    Task ForceCloseAsync(IEnumerable<ManagedApp> apps);

    /// <summary>Leaves Focus Mode and restores the machine to its pre-session state.</summary>
    Task EndAsync();

    /// <summary>Restores a snapshot left behind by a crashed session, if one exists.</summary>
    Task<bool> RecoverOrphanedSessionAsync();

    /// <summary>Increment interruption counter (called by the foreground hook).</summary>
    void RecordInterruptionPrevented(string source);
}
