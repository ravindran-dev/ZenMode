using ZenMode.Models;
using ZenMode.Services.Interfaces;
using Microsoft.Win32;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace ZenMode.Services;

/// <summary>
/// Notification muting uses the documented per-user registry surface that the
/// Windows Settings app itself writes:
///   HKCU\...\PushNotifications\ToastEnabled                     (global toasts)
///   HKCU\...\Notifications\Settings\&lt;AppId&gt;\Enabled       (per-app toasts)
/// Previous values are captured into the session snapshot before any change.
/// ZenMode's own toasts are sent through the Windows App SDK AppNotification API.
/// </summary>
public sealed class NotificationService : INotificationService
{
    private const string PushKey = @"Software\Microsoft\Windows\CurrentVersion\PushNotifications";
    private const string AppSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";

    private readonly ILogService _log;
    private bool _toastApiReady;

    public event EventHandler<string>? ToastActionInvoked;

    public NotificationService(ILogService log) => _log = log;

    public void Initialize()
    {
        try
        {
            var manager = AppNotificationManager.Default;
            manager.NotificationInvoked += (_, args) =>
            {
                if (args.Arguments.TryGetValue("action", out var action))
                    ToastActionInvoked?.Invoke(this, action);
            };
            manager.Register();
            _toastApiReady = true;
        }
        catch (Exception ex)
        {
            // Unpackaged registration can fail on very old Windows builds; the
            // app still works, we just lose our own toasts.
            _log.Error("AppNotificationManager registration failed.", ex);
        }
    }

    // ------------------------------------------------------------------
    // Do Not Disturb
    // ------------------------------------------------------------------

    public void EnterDoNotDisturb(SystemSnapshot snapshot, IEnumerable<string> appsToMute)
    {
        try
        {
            using var push = Registry.CurrentUser.CreateSubKey(PushKey);
            snapshot.PreviousToastEnabled = push.GetValue("ToastEnabled") as int?;
            push.SetValue("ToastEnabled", 0, RegistryValueKind.DWord);
        }
        catch (Exception ex)
        {
            _log.Error("Failed to disable global toasts.", ex);
        }

        // Per-app muting: match the requested names against registered AppIds.
        try
        {
            using var settingsRoot = Registry.CurrentUser.OpenSubKey(AppSettingsKey, writable: true);
            if (settingsRoot is null) return;

            var targets = appsToMute.Where(a => !string.IsNullOrWhiteSpace(a)).ToList();
            foreach (var subKeyName in settingsRoot.GetSubKeyNames())
            {
                bool match = targets.Any(t =>
                    subKeyName.Contains(t.Replace(" ", ""), StringComparison.OrdinalIgnoreCase) ||
                    subKeyName.Contains(t, StringComparison.OrdinalIgnoreCase));
                if (!match) continue;

                using var appKey = settingsRoot.OpenSubKey(subKeyName, writable: true);
                if (appKey is null) continue;

                snapshot.PreviousAppNotificationSettings[subKeyName] = appKey.GetValue("Enabled") as int?;
                appKey.SetValue("Enabled", 0, RegistryValueKind.DWord);
                _log.Info($"Muted notifications for '{subKeyName}'.");
            }
        }
        catch (Exception ex)
        {
            _log.Error("Per-app notification muting failed.", ex);
        }
    }

    public void ExitDoNotDisturb(SystemSnapshot snapshot)
    {
        try
        {
            using var push = Registry.CurrentUser.CreateSubKey(PushKey);
            if (snapshot.PreviousToastEnabled is int prev)
                push.SetValue("ToastEnabled", prev, RegistryValueKind.DWord);
            else
                push.DeleteValue("ToastEnabled", throwOnMissingValue: false);
        }
        catch (Exception ex)
        {
            _log.Error("Failed to restore global toast setting.", ex);
        }

        try
        {
            using var settingsRoot = Registry.CurrentUser.OpenSubKey(AppSettingsKey, writable: true);
            if (settingsRoot is null) return;

            foreach (var (subKeyName, previous) in snapshot.PreviousAppNotificationSettings)
            {
                using var appKey = settingsRoot.OpenSubKey(subKeyName, writable: true);
                if (appKey is null) continue;
                if (previous is int value)
                    appKey.SetValue("Enabled", value, RegistryValueKind.DWord);
                else
                    appKey.DeleteValue("Enabled", throwOnMissingValue: false);
            }
            snapshot.PreviousAppNotificationSettings.Clear();
        }
        catch (Exception ex)
        {
            _log.Error("Failed to restore per-app notification settings.", ex);
        }
    }

    // ------------------------------------------------------------------
    // ZenMode's own toasts
    // ------------------------------------------------------------------

    public void ShowToast(string title, string body, params (string Id, string Label)[] buttons)
    {
        if (!_toastApiReady) return;
        try
        {
            var builder = new AppNotificationBuilder()
                .AddText(title)
                .AddText(body);

            foreach (var (id, label) in buttons)
                builder.AddButton(new AppNotificationButton(label)
                    .AddArgument("action", id));

            AppNotificationManager.Default.Show(builder.BuildNotification());
        }
        catch (Exception ex)
        {
            _log.Error("Failed to show toast.", ex);
        }
    }
}
