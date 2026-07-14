using System.Diagnostics;
using System.Management;
using ZenMode.Helpers;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

/// <summary>
/// One-second telemetry sampler. CPU/disk/network come from performance
/// counters, RAM from GlobalMemoryStatusEx, battery from GetSystemPowerStatus,
/// GPU from the "GPU Engine" counter set, and CPU temperature from the ACPI
/// thermal zone via WMI (present on most laptops, absent on many desktops).
/// </summary>
public sealed class SystemMonitorService : ISystemMonitorService
{
    private const int HistoryLength = 120; // two minutes of samples

    private readonly ILogService _log;
    private readonly List<SystemMetrics> _history = [];
    private readonly object _gate = new();

    private PerformanceCounter? _cpu;
    private PerformanceCounter? _disk;
    private List<PerformanceCounter> _netDown = [];
    private List<PerformanceCounter> _netUp = [];
    private List<PerformanceCounter> _gpu = [];
    private Timer? _timer;
    private bool _wmiTempSupported = true;

    public SystemMetrics? Latest { get; private set; }

    public IReadOnlyList<SystemMetrics> History
    {
        get { lock (_gate) return _history.ToList(); }
    }

    public event EventHandler<SystemMetrics>? Sampled;

    public SystemMonitorService(ILogService log) => _log = log;

    public void Start()
    {
        if (_timer is not null) return;

        // Counter construction is slow (first use spins up the counter DLLs),
        // so do it off the UI thread.
        Task.Run(() =>
        {
            try
            {
                _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total", readOnly: true);
                _disk = new PerformanceCounter("PhysicalDisk", "% Disk Time", "_Total", readOnly: true);
                _cpu.NextValue();
                _disk.NextValue();

                var netCategory = new PerformanceCounterCategory("Network Interface");
                foreach (var instance in netCategory.GetInstanceNames())
                {
                    _netDown.Add(new PerformanceCounter("Network Interface", "Bytes Received/sec", instance, readOnly: true));
                    _netUp.Add(new PerformanceCounter("Network Interface", "Bytes Sent/sec", instance, readOnly: true));
                }

                try
                {
                    var gpuCategory = new PerformanceCounterCategory("GPU Engine");
                    _gpu = gpuCategory.GetInstanceNames()
                        .Where(n => n.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase))
                        .Select(n => new PerformanceCounter("GPU Engine", "Utilization Percentage", n, readOnly: true))
                        .ToList();
                }
                catch { /* GPU counters need WDDM 2.x; fine to run without */ }

                _timer = new Timer(_ => Sample(), null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
            }
            catch (Exception ex)
            {
                _log.Error("System monitor failed to initialise performance counters.", ex);
            }
        });
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private void Sample()
    {
        try
        {
            var metrics = new SystemMetrics();

            metrics.CpuUsagePercent = SafeNext(_cpu);
            metrics.DiskUsagePercent = Math.Min(100, SafeNext(_disk));

            var mem = new NativeMethods.MEMORYSTATUSEX
            {
                dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MEMORYSTATUSEX>()
            };
            if (NativeMethods.GlobalMemoryStatusEx(ref mem))
            {
                metrics.RamUsagePercent = mem.dwMemoryLoad;
                metrics.RamTotalGb = mem.ullTotalPhys / (1024.0 * 1024 * 1024);
                metrics.RamUsedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024 * 1024);
            }

            metrics.NetworkDownKbps = _netDown.Sum(SafeNext) * 8 / 1000.0;
            metrics.NetworkUpKbps = _netUp.Sum(SafeNext) * 8 / 1000.0;

            if (_gpu.Count > 0)
                metrics.GpuUsagePercent = Math.Min(100, _gpu.Sum(SafeNext));

            if (NativeMethods.GetSystemPowerStatus(out var power))
            {
                if (power.BatteryLifePercent <= 100)
                    metrics.BatteryPercent = power.BatteryLifePercent;
                metrics.IsOnAcPower = power.ACLineStatus == 1;
            }

            metrics.CpuTemperatureC = ReadCpuTemperature();

            lock (_gate)
            {
                _history.Add(metrics);
                if (_history.Count > HistoryLength)
                    _history.RemoveAt(0);
            }
            Latest = metrics;
            Sampled?.Invoke(this, metrics);
        }
        catch (Exception ex)
        {
            _log.Error("Telemetry sample failed.", ex);
        }
    }

    private double? ReadCpuTemperature()
    {
        if (!_wmiTempSupported) return null;
        try
        {
            using var searcher = new ManagementObjectSearcher(
                @"root\WMI", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
            foreach (ManagementObject obj in searcher.Get())
            {
                // Value is tenths of Kelvin.
                double kelvin10 = Convert.ToDouble(obj["CurrentTemperature"]);
                return Math.Round(kelvin10 / 10.0 - 273.15, 1);
            }
            return null;
        }
        catch
        {
            // Not exposed on this machine — stop asking.
            _wmiTempSupported = false;
            return null;
        }
    }

    private static float SafeNext(PerformanceCounter? counter)
    {
        try { return counter?.NextValue() ?? 0f; }
        catch { return 0f; }
    }

    public void Dispose()
    {
        Stop();
        _cpu?.Dispose();
        _disk?.Dispose();
        foreach (var c in _netDown.Concat(_netUp).Concat(_gpu)) c.Dispose();
    }
}
