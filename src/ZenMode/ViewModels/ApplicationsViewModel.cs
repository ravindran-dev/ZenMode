using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.ViewModels;

public partial class ApplicationsViewModel : ObservableObject
{
    private readonly IProcessService _processes;
    private readonly IAppDetectionService _detection;
    private readonly ILogService _log;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string _filterText = string.Empty;
    [ObservableProperty] private bool _showOnlyWindowed = true;

    private List<ProcessInfo> _all = [];
    public ObservableCollection<ProcessInfo> Processes { get; } = [];

    public ApplicationsViewModel(IProcessService processes, IAppDetectionService detection, ILogService log)
    {
        _processes = processes;
        _detection = detection;
        _log = log;
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        IsLoading = true;
        try
        {
            _all = await _processes.GetRunningProcessesAsync();
            foreach (var p in _all)
                p.Category = _detection.Categorize(p.Name);
            ApplyFilter();
        }
        finally
        {
            IsLoading = false;
        }
    }

    partial void OnFilterTextChanged(string value) => ApplyFilter();
    partial void OnShowOnlyWindowedChanged(bool value) => ApplyFilter();

    private void ApplyFilter()
    {
        Processes.Clear();
        IEnumerable<ProcessInfo> query = _all;
        if (ShowOnlyWindowed)
            query = query.Where(p => p.HasVisibleWindow);
        if (!string.IsNullOrWhiteSpace(FilterText))
            query = query.Where(p => p.Name.Contains(FilterText, StringComparison.OrdinalIgnoreCase));
        foreach (var p in query.Take(200))
            Processes.Add(p);
    }

    [RelayCommand]
    private async Task CloseProcessAsync(ProcessInfo info)
    {
        if (!info.IsSafeToModify)
        {
            StatusMessage = $"'{info.Name}' is protected and cannot be closed by ZenMode.";
            return;
        }
        var result = await _processes.CloseGracefullyAsync(new ManagedApp { Name = info.Name, ProcessName = info.Name });
        StatusMessage = result.Outcome switch
        {
            CloseOutcome.Closed => $"Closed {info.Name}.",
            CloseOutcome.SkippedUnsavedWork => $"{info.Name} may have unsaved work — close it manually to be safe.",
            CloseOutcome.NotRunning => $"{info.Name} is no longer running.",
            _ => $"Could not close {info.Name}."
        };
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task SuspendProcessAsync(ProcessInfo info)
    {
        if (!info.IsSafeToModify)
        {
            StatusMessage = $"'{info.Name}' is protected and cannot be suspended.";
            return;
        }
        bool ok = _processes.SuspendProcess(info.Id);
        StatusMessage = ok ? $"Suspended {info.Name}. Resume it from this page when needed."
                           : $"Could not suspend {info.Name}.";
        _log.Info(StatusMessage);
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task ResumeProcessAsync(ProcessInfo info)
    {
        bool ok = _processes.ResumeProcess(info.Id);
        StatusMessage = ok ? $"Resumed {info.Name}." : $"Could not resume {info.Name}.";
        await RefreshAsync();
    }
}
