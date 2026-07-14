using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZenMode.Helpers;
using ZenMode.Services.Interfaces;

namespace ZenMode.ViewModels;

public partial class WebsiteBlockingViewModel : ObservableObject
{
    public static readonly string[] QuickBlockPresets =
    [
        "youtube.com", "instagram.com", "reddit.com", "facebook.com",
        "x.com", "twitter.com", "twitch.tv", "tiktok.com", "netflix.com"
    ];

    private readonly IHostsFileService _hosts;
    private readonly ILogService _log;

    [ObservableProperty] private bool _canModifyHosts;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string _newDomain = string.Empty;

    public ObservableCollection<string> ActiveBlocks { get; } = [];
    public ObservableCollection<string> PendingBlocks { get; } = [];

    public bool IsElevated => AdminHelper.IsElevated;

    public WebsiteBlockingViewModel(IHostsFileService hosts, ILogService log)
    {
        _hosts = hosts;
        _log = log;
        foreach (var preset in QuickBlockPresets)
            PendingBlocks.Add(preset);
    }

    public async Task LoadAsync()
    {
        CanModifyHosts = _hosts.CanModifyHostsFile;
        ActiveBlocks.Clear();
        foreach (var d in await _hosts.GetActiveBlocksAsync())
            ActiveBlocks.Add(d);
    }

    [RelayCommand]
    private void AddDomain()
    {
        string d = NewDomain.Trim();
        if (d.Length == 0) return;
        if (!PendingBlocks.Contains(d, StringComparer.OrdinalIgnoreCase))
            PendingBlocks.Add(d);
        NewDomain = string.Empty;
    }

    [RelayCommand]
    private void RemovePending(string domain) => PendingBlocks.Remove(domain);

    [RelayCommand]
    private async Task BlockNowAsync()
    {
        if (!CanModifyHosts)
        {
            StatusMessage = "Restart ZenMode as administrator to modify the hosts file.";
            return;
        }
        try
        {
            await _hosts.BlockAsync(PendingBlocks);
            StatusMessage = $"Blocked {PendingBlocks.Count} sites. They stay blocked until you unblock or a session ends.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _log.Error("Manual block failed.", ex);
            StatusMessage = $"Blocking failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task UnblockAllAsync()
    {
        if (!CanModifyHosts)
        {
            StatusMessage = "Restart ZenMode as administrator to modify the hosts file.";
            return;
        }
        try
        {
            await _hosts.UnblockAllAsync();
            StatusMessage = "All ZenMode website blocks removed.";
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _log.Error("Unblock failed.", ex);
            StatusMessage = $"Unblocking failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void RelaunchElevated()
    {
        if (AdminHelper.RelaunchElevated())
            Microsoft.UI.Xaml.Application.Current.Exit();
    }
}
