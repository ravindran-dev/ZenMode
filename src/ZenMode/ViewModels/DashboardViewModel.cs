using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZenMode.Models;
using ZenMode.Services.Interfaces;
using Microsoft.UI.Dispatching;

namespace ZenMode.ViewModels;

public partial class DashboardViewModel : ObservableObject
{
    private readonly IFocusSessionService _session;
    private readonly IProfileService _profiles;
    private readonly ISystemMonitorService _monitor;
    private readonly ISuggestionService _suggestions;
    private readonly ILogService _log;
    private readonly DispatcherQueue _dispatcher;

    private DispatcherQueueTimer? _elapsedTimer;

    [ObservableProperty] private bool _isSessionActive;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _busyStep = string.Empty;
    [ObservableProperty] private double _busyPercent;
    [ObservableProperty] private string _elapsedText = "00:00:00";
    [ObservableProperty] private string _activeProfileName = string.Empty;
    [ObservableProperty] private FocusProfile? _selectedProfile;
    [ObservableProperty] private string _statusMessage = string.Empty;

    // Live metrics for the cards + charts.
    [ObservableProperty] private double _cpuPercent;
    [ObservableProperty] private double _ramPercent;
    [ObservableProperty] private string _ramDetail = string.Empty;
    [ObservableProperty] private double _diskPercent;
    [ObservableProperty] private double _gpuPercent;
    [ObservableProperty] private string _temperatureText = "—";
    [ObservableProperty] private string _batteryText = "—";
    [ObservableProperty] private string _networkText = "—";

    public ObservableCollection<FocusProfile> Profiles { get; } = [];
    public ObservableCollection<Suggestion> Suggestions { get; } = [];
    public ObservableCollection<double> CpuHistory { get; } = [];
    public ObservableCollection<double> RamHistory { get; } = [];

    /// <summary>Raised when session start skipped apps with unsaved work; the page shows a dialog.</summary>
    public event EventHandler<List<CloseResult>>? UnsavedWorkDetected;

    public DashboardViewModel(
        IFocusSessionService session,
        IProfileService profiles,
        ISystemMonitorService monitor,
        ISuggestionService suggestions,
        ILogService log,
        DispatcherQueue dispatcher)
    {
        _session = session;
        _profiles = profiles;
        _monitor = monitor;
        _suggestions = suggestions;
        _log = log;
        _dispatcher = dispatcher;

        _session.StateChanged += (_, state) => _dispatcher.TryEnqueue(() => OnSessionStateChanged(state));
        _session.Progress += (_, p) => _dispatcher.TryEnqueue(() =>
        {
            BusyStep = p.Step;
            BusyPercent = p.Percent;
        });
        _monitor.Sampled += (_, m) => _dispatcher.TryEnqueue(() => ApplyMetrics(m));

        IsSessionActive = _session.State == FocusSessionState.Active;
    }

    public async Task LoadAsync()
    {
        Profiles.Clear();
        foreach (var p in await _profiles.GetAllAsync())
            Profiles.Add(p);
        SelectedProfile ??= Profiles.FirstOrDefault();

        Suggestions.Clear();
        foreach (var s in await _suggestions.GetSuggestionsAsync())
            Suggestions.Add(s);
    }

    [RelayCommand]
    private async Task StartFocusAsync()
    {
        if (SelectedProfile is null || IsBusy || IsSessionActive) return;
        IsBusy = true;
        StatusMessage = string.Empty;
        try
        {
            var skipped = await _session.StartAsync(SelectedProfile);
            if (skipped.Count > 0)
                UnsavedWorkDetected?.Invoke(this, skipped);
        }
        catch (Exception ex)
        {
            _log.Error("Start focus failed.", ex);
            StatusMessage = $"Could not start Focus Mode: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task EndFocusAsync()
    {
        if (!IsSessionActive || IsBusy) return;
        IsBusy = true;
        try
        {
            await _session.EndAsync();
            StatusMessage = "Session complete. Everything has been restored.";
            await LoadAsync(); // refresh suggestions with new data
        }
        catch (Exception ex)
        {
            _log.Error("End focus failed.", ex);
            StatusMessage = $"Restore hit a problem (details in the log): {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ForceCloseSkippedAsync(IEnumerable<string> processNames)
    {
        var apps = processNames.Select(n => new ManagedApp { Name = n, ProcessName = n }).ToList();
        await _session.ForceCloseAsync(apps);
    }

    private void OnSessionStateChanged(FocusSessionState state)
    {
        IsSessionActive = state == FocusSessionState.Active;
        ActiveProfileName = _session.ActiveProfile?.Name ?? string.Empty;

        if (IsSessionActive)
        {
            _elapsedTimer ??= _dispatcher.CreateTimer();
            _elapsedTimer.Interval = TimeSpan.FromSeconds(1);
            _elapsedTimer.Tick += (_, _) =>
            {
                if (_session.SessionStartedLocal is DateTime started)
                    ElapsedText = (DateTime.Now - started).ToString(@"hh\:mm\:ss");
            };
            _elapsedTimer.Start();
        }
        else
        {
            _elapsedTimer?.Stop();
            ElapsedText = "00:00:00";
        }
    }

    private void ApplyMetrics(SystemMetrics m)
    {
        CpuPercent = Math.Round(m.CpuUsagePercent, 0);
        RamPercent = Math.Round(m.RamUsagePercent, 0);
        RamDetail = $"{m.RamUsedGb:0.0} / {m.RamTotalGb:0.0} GB";
        DiskPercent = Math.Round(m.DiskUsagePercent, 0);
        GpuPercent = Math.Round(m.GpuUsagePercent, 0);
        TemperatureText = m.CpuTemperatureC is double t ? $"{t:0.#} °C" : "N/A";
        BatteryText = m.BatteryPercent is int b
            ? $"{b}%{(m.IsOnAcPower == true ? " ⚡" : "")}"
            : "AC power";
        NetworkText = $"↓ {FormatKbps(m.NetworkDownKbps)}  ↑ {FormatKbps(m.NetworkUpKbps)}";

        Push(CpuHistory, m.CpuUsagePercent);
        Push(RamHistory, m.RamUsagePercent);
    }

    private static void Push(ObservableCollection<double> series, double value)
    {
        series.Add(value);
        while (series.Count > 60) series.RemoveAt(0);
    }

    private static string FormatKbps(double kbps) =>
        kbps >= 1000 ? $"{kbps / 1000:0.0} Mbps" : $"{kbps:0} Kbps";
}
