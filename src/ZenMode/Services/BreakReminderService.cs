using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

/// <summary>
/// Sends break-reminder toasts on the profile's cadence (25 / 50 / 90 min)
/// while a session is active. Suggestions rotate so reminders don't go stale.
/// </summary>
public sealed class BreakReminderService : IDisposable
{
    private static readonly string[] BreakIdeas =
    [
        "Stand up and stretch for two minutes.",
        "Drink a glass of water.",
        "Take a short walk — your eyes and back will thank you.",
        "Look at something 20 feet away for 20 seconds (20-20-20 rule).",
        "Roll your shoulders and unclench your jaw."
    ];

    private readonly IFocusSessionService _session;
    private readonly INotificationService _notifications;
    private readonly IAnalyticsService _analytics;
    private readonly ILogService _log;

    private Timer? _timer;
    private int _ideaIndex;

    public BreakReminderService(
        IFocusSessionService session,
        INotificationService notifications,
        IAnalyticsService analytics,
        ILogService log)
    {
        _session = session;
        _notifications = notifications;
        _analytics = analytics;
        _log = log;

        _session.StateChanged += OnSessionStateChanged;
    }

    public bool Enabled { get; set; } = true;

    private void OnSessionStateChanged(object? sender, FocusSessionState state)
    {
        _timer?.Dispose();
        _timer = null;

        if (state != FocusSessionState.Active || !Enabled) return;

        int minutes = _session.ActiveProfile?.BreakIntervalMinutes ?? 0;
        if (minutes <= 0) return;

        var interval = TimeSpan.FromMinutes(minutes);
        _timer = new Timer(_ => Remind(), null, interval, interval);
        _log.Info($"Break reminders scheduled every {minutes} minutes.");
    }

    private void Remind()
    {
        if (_session.State != FocusSessionState.Active) return;

        string idea = BreakIdeas[_ideaIndex++ % BreakIdeas.Length];
        _notifications.ShowToast("Time for a break", idea, ("resume", "Resume"), ("end-session", "End Session"));

        if (_session.CurrentSession is { } current)
        {
            _ = _analytics.LogEventAsync(new Models.SessionEvent
            {
                SessionId = current.Id,
                Type = Models.SessionEventType.BreakReminder,
                Detail = idea
            });
        }
    }

    public void Dispose()
    {
        _session.StateChanged -= OnSessionStateChanged;
        _timer?.Dispose();
    }
}
