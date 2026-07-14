using ZenMode.Models;

namespace ZenMode.Services.Interfaces;

/// <summary>
/// Two responsibilities: (1) mute Windows toast notifications globally and for
/// selected apps during a session, recording previous state into the snapshot;
/// (2) send ZenMode's own toasts (break reminders, auto-focus prompts).
/// </summary>
public interface INotificationService
{
    /// <summary>Disables toasts globally and for the listed apps. State goes into <paramref name="snapshot"/>.</summary>
    void EnterDoNotDisturb(SystemSnapshot snapshot, IEnumerable<string> appsToMute);

    /// <summary>Restores every notification setting recorded in the snapshot.</summary>
    void ExitDoNotDisturb(SystemSnapshot snapshot);

    /// <summary>Shows a ZenMode toast. Button ids surface through <see cref="ToastActionInvoked"/>.</summary>
    void ShowToast(string title, string body, params (string Id, string Label)[] buttons);

    event EventHandler<string>? ToastActionInvoked;

    void Initialize();
}
