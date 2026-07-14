namespace ZenMode.Models;

/// <summary>
/// Everything ZenMode changed on the machine for the active session, captured
/// BEFORE the change is made. Serialised to disk immediately so that a crash or
/// power loss can never leave the system permanently modified — on next launch
/// ZenMode finds the snapshot and restores it.
/// </summary>
public class SystemSnapshot
{
    public long SessionId { get; set; }
    public DateTime CapturedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Active power scheme GUID before the session.</summary>
    public Guid? PreviousPowerScheme { get; set; }

    /// <summary>Hosts file content before ZenMode added its block section.</summary>
    public string? HostsBackupPath { get; set; }

    /// <summary>Global toast setting (HKCU PushNotifications\ToastEnabled) before the session; null = value absent.</summary>
    public int? PreviousToastEnabled { get; set; }

    /// <summary>Per-app notification "Enabled" registry values before muting. Key = registry subkey name.</summary>
    public Dictionary<string, int?> PreviousAppNotificationSettings { get; set; } = [];

    /// <summary>Apps ZenMode closed, so they can be relaunched when the session ends.</summary>
    public List<ClosedAppRecord> ClosedApps { get; set; } = [];

    /// <summary>Process priority changes: pid → original priority class value.</summary>
    public List<PriorityChangeRecord> PriorityChanges { get; set; } = [];

    /// <summary>Processes suspended by the session.</summary>
    public List<int> SuspendedProcessIds { get; set; } = [];
}

public class ClosedAppRecord
{
    public string Name { get; set; } = string.Empty;
    public string ProcessName { get; set; } = string.Empty;
    public string? ExecutablePath { get; set; }
    public WindowPlacementRecord? Placement { get; set; }
}

public class PriorityChangeRecord
{
    public int ProcessId { get; set; }
    public string ProcessName { get; set; } = string.Empty;
    public int OriginalPriorityClass { get; set; }
    public long OriginalAffinityMask { get; set; }
    public bool AffinityChanged { get; set; }
}

/// <summary>Serialisable form of WINDOWPLACEMENT for restoring window positions.</summary>
public class WindowPlacementRecord
{
    public int ShowCmd { get; set; }
    public int Left { get; set; }
    public int Top { get; set; }
    public int Right { get; set; }
    public int Bottom { get; set; }
}
