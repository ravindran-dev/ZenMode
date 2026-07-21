using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZenMode.Helpers;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsService _settings;
    private readonly IStartupService _startup;
    private readonly IProfileService _profiles;
    private readonly IDatabaseService _db;
    private readonly ILogService _log;

    private AppSettings _model = new();
    private bool _loading;

    [ObservableProperty] private bool _runAtStartup;
    [ObservableProperty] private bool _minimizeToTray;
    [ObservableProperty] private bool _closeToTray;
    [ObservableProperty] private bool _autoUpdateCheck;
    [ObservableProperty] private bool _autoFocusPrompts;
    [ObservableProperty] private bool _smartAppDetection;
    [ObservableProperty] private bool _breakRemindersEnabled;
    [ObservableProperty] private string _theme = "System";
    [ObservableProperty] private string _startFocusHotkey = "Ctrl+Alt+F";
    [ObservableProperty] private string _statusMessage = string.Empty;

    public bool IsElevated => AdminHelper.IsElevated;
    public string ElevationText => IsElevated
        ? "ZenMode is running as administrator — website blocking and power plans are fully available."
        : "ZenMode is running without elevation. Website blocking needs administrator mode.";

    public List<string> ThemeOptions { get; } = ["System", "Light", "Dark"];

    /// <summary>Set by the page so import/export can open file pickers on the window.</summary>
    public Func<Task<string?>>? PickImportFileAsync { get; set; }
    public Func<string, Task<string?>>? PickExportFileAsync { get; set; }

    public SettingsViewModel(
        ISettingsService settings,
        IStartupService startup,
        IProfileService profiles,
        IDatabaseService db,
        ILogService log)
    {
        _settings = settings;
        _startup = startup;
        _profiles = profiles;
        _db = db;
        _log = log;
    }

    public async Task LoadAsync()
    {
        _loading = true;
        try
        {
            _model = await _settings.GetAsync();
            RunAtStartup = _startup.IsEnabled();
            MinimizeToTray = _model.MinimizeToTray;
            CloseToTray = _model.CloseToTray;
            AutoUpdateCheck = _model.AutoUpdateCheck;
            AutoFocusPrompts = _model.AutoFocusPrompts;
            SmartAppDetection = _model.SmartAppDetection;
            BreakRemindersEnabled = _model.BreakRemindersEnabled;
            Theme = _model.Theme;
            StartFocusHotkey = _model.StartFocusHotkey;
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnRunAtStartupChanged(bool value)
    {
        if (_loading) return;
        _startup.SetEnabled(value);
        _model.RunAtStartup = value;
        _ = PersistAsync();
    }

    partial void OnMinimizeToTrayChanged(bool value) { if (!_loading) { _model.MinimizeToTray = value; _ = PersistAsync(); } }
    partial void OnCloseToTrayChanged(bool value) { if (!_loading) { _model.CloseToTray = value; _ = PersistAsync(); } }
    partial void OnAutoUpdateCheckChanged(bool value) { if (!_loading) { _model.AutoUpdateCheck = value; _ = PersistAsync(); } }
    partial void OnAutoFocusPromptsChanged(bool value) { if (!_loading) { _model.AutoFocusPrompts = value; _ = PersistAsync(); } }
    partial void OnSmartAppDetectionChanged(bool value) { if (!_loading) { _model.SmartAppDetection = value; _ = PersistAsync(); } }
    partial void OnBreakRemindersEnabledChanged(bool value) { if (!_loading) { _model.BreakRemindersEnabled = value; _ = PersistAsync(); } }
    partial void OnThemeChanged(string value) { if (!_loading) { _model.Theme = value; _ = PersistAsync(); } }
    partial void OnStartFocusHotkeyChanged(string value) { if (!_loading) { _model.StartFocusHotkey = value; _ = PersistAsync(); } }

    private async Task PersistAsync() => await _settings.SaveAsync(_model);

    [RelayCommand]
    private async Task ExportProfilesAsync()
    {
        if (PickExportFileAsync is null) return;
        try
        {
            string? path = await PickExportFileAsync($"zenmode-profiles-{DateTime.Now:yyyyMMdd}.json");
            if (path is null) return;
            await File.WriteAllTextAsync(path, await _profiles.ExportAsync());
            StatusMessage = $"Profiles exported to {path}.";
        }
        catch (Exception ex)
        {
            _log.Error("Profile export failed.", ex);
            StatusMessage = $"Export failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ImportProfilesAsync()
    {
        if (PickImportFileAsync is null) return;
        try
        {
            string? path = await PickImportFileAsync();
            if (path is null) return;
            int count = await _profiles.ImportAsync(await File.ReadAllTextAsync(path));
            StatusMessage = $"Imported {count} profiles.";
        }
        catch (Exception ex)
        {
            _log.Error("Profile import failed.", ex);
            StatusMessage = $"Import failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task BackupConfigurationAsync()
    {
        if (PickExportFileAsync is null) return;
        try
        {
            string? path = await PickExportFileAsync($"zenmode-backup-{DateTime.Now:yyyyMMdd}.db");
            if (path is null) return;
            // SQLite in WAL mode: a plain copy of a quiesced db is a valid backup.
            await Task.Run(() => File.Copy(_db.DatabasePath, path, overwrite: true));
            StatusMessage = $"Configuration backed up to {path}.";
        }
        catch (Exception ex)
        {
            _log.Error("Backup failed.", ex);
            StatusMessage = $"Backup failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void RelaunchElevated()
    {
        if (AdminHelper.RelaunchElevated())
            Microsoft.UI.Xaml.Application.Current.Exit();
    }

    [RelayCommand]
    private void OpenLogFolder()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_log.LogDirectory)
            {
                UseShellExecute = true
            });
        }
        catch { /* folder may not exist yet */ }
    }
}
