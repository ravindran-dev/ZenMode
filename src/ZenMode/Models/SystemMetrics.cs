namespace ZenMode.Models;

/// <summary>One sample of live machine telemetry shown on the dashboard.</summary>
public class SystemMetrics
{
    public DateTime Timestamp { get; set; } = DateTime.Now;

    public double CpuUsagePercent { get; set; }
    public double RamUsagePercent { get; set; }
    public double RamUsedGb { get; set; }
    public double RamTotalGb { get; set; }
    public double DiskUsagePercent { get; set; }
    public double GpuUsagePercent { get; set; }
    /// <summary>°C; null when no thermal sensor is exposed by WMI.</summary>
    public double? CpuTemperatureC { get; set; }
    /// <summary>0-100; null on machines without a battery.</summary>
    public int? BatteryPercent { get; set; }
    public bool? IsOnAcPower { get; set; }
    public double NetworkDownKbps { get; set; }
    public double NetworkUpKbps { get; set; }
}

/// <summary>A running process row for the Applications page / CPU optimiser.</summary>
public class ProcessInfo
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? WindowTitle { get; set; }
    public double MemoryMb { get; set; }
    public double CpuPercent { get; set; }
    public bool IsSafeToModify { get; set; }
    public bool HasVisibleWindow { get; set; }
    public string? ExecutablePath { get; set; }
    public AppCategory Category { get; set; } = AppCategory.Unknown;

    public string MemoryText =>
        MemoryMb >= 1024 ? $"{MemoryMb / 1024:0.00} GB" : $"{MemoryMb:0} MB";

    // Accessible names for the icon-only action buttons on the Applications page.
    public string CloseLabel => $"Close {Name}";
    public string SuspendLabel => $"Suspend {Name}";
    public string ResumeLabel => $"Resume {Name}";
}

public enum AppCategory
{
    Unknown,
    Development,
    Browser,
    Game,
    MediaPlayer,
    Social,
    Streaming,
    Office,
    System
}
