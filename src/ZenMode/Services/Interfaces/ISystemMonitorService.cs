using ZenMode.Models;

namespace ZenMode.Services.Interfaces;

/// <summary>
/// Samples CPU / RAM / disk / GPU / battery / network once per second using
/// performance counters, WMI and Win32 power APIs, and keeps a rolling window
/// for the dashboard charts.
/// </summary>
public interface ISystemMonitorService : IDisposable
{
    void Start();
    void Stop();

    SystemMetrics? Latest { get; }
    IReadOnlyList<SystemMetrics> History { get; }

    event EventHandler<SystemMetrics>? Sampled;
}
