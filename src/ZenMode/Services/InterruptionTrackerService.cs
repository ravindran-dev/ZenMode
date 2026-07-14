using System.Diagnostics;
using ZenMode.Helpers;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

/// <summary>
/// Uses a WinEvent foreground hook (the lightweight alternative to a full ETW
/// session) to notice when a distracting app steals focus during a session.
/// Each such switch is counted as a prevented/logged interruption and feeds the
/// "Discord has interrupted you 19 times this week" suggestions.
/// </summary>
public sealed class InterruptionTrackerService : IDisposable
{
    private readonly IFocusSessionService _session;
    private readonly IAppDetectionService _detection;
    private readonly ILogService _log;

    private IntPtr _hook;
    // The delegate must stay referenced for the lifetime of the hook or the GC
    // will collect it out from under native code.
    private NativeMethods.WinEventDelegate? _callback;

    public InterruptionTrackerService(
        IFocusSessionService session,
        IAppDetectionService detection,
        ILogService log)
    {
        _session = session;
        _detection = detection;
        _log = log;
        _session.StateChanged += OnStateChanged;
    }

    private void OnStateChanged(object? sender, FocusSessionState state)
    {
        if (state == FocusSessionState.Active) Install();
        else Uninstall();
    }

    private void Install()
    {
        if (_hook != IntPtr.Zero) return;
        _callback = OnForegroundChanged;
        _hook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND, NativeMethods.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero, _callback, 0, 0, NativeMethods.WINEVENT_OUTOFCONTEXT);
        if (_hook == IntPtr.Zero)
            _log.Warn("Failed to install foreground hook; interruption tracking disabled.");
    }

    private void Uninstall()
    {
        if (_hook == IntPtr.Zero) return;
        NativeMethods.UnhookWinEvent(_hook);
        _hook = IntPtr.Zero;
        _callback = null;
    }

    private void OnForegroundChanged(
        IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        try
        {
            if (hwnd == IntPtr.Zero) return;
            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0) return;

            using var process = Process.GetProcessById((int)pid);
            var category = _detection.Categorize(process.ProcessName);
            if (category is AppCategory.Social or AppCategory.Game or AppCategory.MediaPlayer or AppCategory.Streaming)
                _session.RecordInterruptionPrevented(process.ProcessName);
        }
        catch
        {
            // Process may have exited between the event and the query.
        }
    }

    public void Dispose()
    {
        _session.StateChanged -= OnStateChanged;
        Uninstall();
    }
}
