using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.ViewModels;

public partial class ProfilesViewModel : ObservableObject
{
    private readonly IProfileService _profiles;
    private readonly ILogService _log;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    private FocusProfile? _selectedProfile;

    [ObservableProperty] private string _statusMessage = string.Empty;

    // Editable working copies of the selected profile's lists (ObservableCollection
    // so the ListViews update live while editing).
    public ObservableCollection<ManagedApp> AppsToLaunch { get; } = [];
    public ObservableCollection<ManagedApp> AppsToClose { get; } = [];
    public ObservableCollection<string> BlockedWebsites { get; } = [];
    public ObservableCollection<string> MutedApps { get; } = [];

    public ObservableCollection<FocusProfile> Profiles { get; } = [];

    public bool HasSelection => SelectedProfile is not null;

    public List<string> PowerPlanOptions { get; } = ["None", "HighPerformance", "UltimatePerformance"];
    public List<int> BreakIntervalOptions { get; } = [0, 25, 50, 90];

    public ProfilesViewModel(IProfileService profiles, ILogService log)
    {
        _profiles = profiles;
        _log = log;
    }

    public async Task LoadAsync()
    {
        int? keepId = SelectedProfile?.Id;
        Profiles.Clear();
        foreach (var p in await _profiles.GetAllAsync())
            Profiles.Add(p);
        SelectedProfile = Profiles.FirstOrDefault(p => p.Id == keepId) ?? Profiles.FirstOrDefault();
    }

    partial void OnSelectedProfileChanged(FocusProfile? value)
    {
        AppsToLaunch.Clear();
        AppsToClose.Clear();
        BlockedWebsites.Clear();
        MutedApps.Clear();
        if (value is null) return;

        foreach (var a in value.AppsToLaunch) AppsToLaunch.Add(a);
        foreach (var a in value.AppsToClose) AppsToClose.Add(a);
        foreach (var w in value.BlockedWebsites) BlockedWebsites.Add(w);
        foreach (var m in value.MutedNotificationApps) MutedApps.Add(m);
    }

    [RelayCommand]
    private async Task NewProfileAsync()
    {
        var profile = new FocusProfile { Name = "New Profile", Glyph = "" };
        await _profiles.SaveAsync(profile);
        await LoadAsync();
        SelectedProfile = Profiles.FirstOrDefault(p => p.Id == profile.Id);
    }

    [RelayCommand]
    private async Task DuplicateProfileAsync()
    {
        if (SelectedProfile is null) return;
        var copy = SelectedProfile.Clone();
        copy.Id = 0;
        copy.Name = $"{SelectedProfile.Name} (copy)";
        await _profiles.SaveAsync(copy);
        await LoadAsync();
        SelectedProfile = Profiles.FirstOrDefault(p => p.Id == copy.Id);
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (SelectedProfile is null) return;

        SelectedProfile.AppsToLaunch = [.. AppsToLaunch];
        SelectedProfile.AppsToClose = [.. AppsToClose];
        SelectedProfile.BlockedWebsites = [.. BlockedWebsites];
        SelectedProfile.MutedNotificationApps = [.. MutedApps];

        await _profiles.SaveAsync(SelectedProfile);
        StatusMessage = $"Saved '{SelectedProfile.Name}'.";
        _log.Info($"Profile '{SelectedProfile.Name}' saved.");
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (SelectedProfile is null) return;
        string name = SelectedProfile.Name;
        await _profiles.DeleteAsync(SelectedProfile.Id);
        StatusMessage = $"Deleted '{name}'.";
        SelectedProfile = null;
        await LoadAsync();
    }

    // --- list editing --------------------------------------------------

    [RelayCommand]
    private void AddLaunchApp() => AppsToLaunch.Add(new ManagedApp { Name = "New app" });

    [RelayCommand]
    private void RemoveLaunchApp(ManagedApp app) => AppsToLaunch.Remove(app);

    [RelayCommand]
    private void AddCloseApp() => AppsToClose.Add(new ManagedApp { Name = "New app" });

    [RelayCommand]
    private void RemoveCloseApp(ManagedApp app) => AppsToClose.Remove(app);

    [RelayCommand]
    private void RemoveWebsite(string site) => BlockedWebsites.Remove(site);

    public void AddWebsite(string domain)
    {
        domain = domain.Trim();
        if (domain.Length == 0) return;
        if (!BlockedWebsites.Contains(domain, StringComparer.OrdinalIgnoreCase))
            BlockedWebsites.Add(domain);
    }

    [RelayCommand]
    private void RemoveMutedApp(string app) => MutedApps.Remove(app);

    public void AddMutedApp(string app)
    {
        app = app.Trim();
        if (app.Length == 0) return;
        if (!MutedApps.Contains(app, StringComparer.OrdinalIgnoreCase))
            MutedApps.Add(app);
    }
}
