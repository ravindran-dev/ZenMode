namespace ZenMode.Models;

/// <summary>A single focus session, persisted for analytics.</summary>
public class FocusSession
{
    public long Id { get; set; }
    public int ProfileId { get; set; }
    public string ProfileName { get; set; } = string.Empty;
    public DateTime StartTimeUtc { get; set; }
    public DateTime? EndTimeUtc { get; set; }
    public int PlannedMinutes { get; set; }

    public int AppsClosed { get; set; }
    public int WebsitesBlocked { get; set; }
    public int InterruptionsPrevented { get; set; }
    public double CpuSavedPercent { get; set; }
    public double EstimatedBatterySavedPercent { get; set; }

    public TimeSpan Duration =>
        (EndTimeUtc ?? DateTime.UtcNow) - StartTimeUtc;
}

/// <summary>Timestamped event inside a session (app closed, site blocked, break, …).</summary>
public class SessionEvent
{
    public long Id { get; set; }
    public long SessionId { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public SessionEventType Type { get; set; }
    public string Detail { get; set; } = string.Empty;
}

public enum SessionEventType
{
    SessionStarted,
    SessionEnded,
    AppClosed,
    AppCloseSkippedUnsavedWork,
    AppLaunched,
    WebsiteBlocked,
    NotificationMuted,
    PowerPlanChanged,
    PriorityReduced,
    ProcessSuspended,
    InterruptionPrevented,
    BreakReminder,
    ScriptExecuted,
    RestoreCompleted,
    Error
}
