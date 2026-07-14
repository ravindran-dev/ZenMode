using System.Runtime.InteropServices;
using ZenMode.Helpers;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

/// <summary>
/// Notification-area icon implemented directly on Shell_NotifyIcon with a
/// window subclass for the callback message — no third-party dependencies.
/// Left-click restores the window; the host wires <see cref="TrayActivated"/>.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly ILogService _log;

    private IntPtr _hwnd;
    private NativeMethods.SubclassProc? _subclassProc; // kept alive for the native hook
    private bool _iconVisible;

    public event EventHandler? TrayActivated;

    public TrayIconService(ILogService log) => _log = log;

    /// <summary>Attach to the main window. Must be called from the UI thread after the window exists.</summary>
    public void Attach(IntPtr hwnd)
    {
        _hwnd = hwnd;
        _subclassProc = WndProc;
        if (!NativeMethods.SetWindowSubclass(_hwnd, _subclassProc, IntPtr.Zero, IntPtr.Zero))
            _log.Warn("Tray icon: window subclass failed.");
    }

    public void ShowIcon(string tooltip)
    {
        if (_hwnd == IntPtr.Zero) return;

        var data = BuildData(tooltip);
        if (NativeMethods.Shell_NotifyIcon(_iconVisible ? NativeMethods.NIM_MODIFY : NativeMethods.NIM_ADD, ref data))
            _iconVisible = true;
    }

    public void UpdateTooltip(string tooltip)
    {
        if (!_iconVisible) return;
        var data = BuildData(tooltip);
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
    }

    public void HideIcon()
    {
        if (!_iconVisible) return;
        var data = BuildData(string.Empty);
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref data);
        _iconVisible = false;
    }

    public void MinimizeToTray()
    {
        NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_HIDE);
        ShowIcon("ZenMode — click to open");
    }

    public void RestoreFromTray()
    {
        NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_RESTORE);
        NativeMethods.SetForegroundWindow(_hwnd);
    }

    private NativeMethods.NOTIFYICONDATA BuildData(string tooltip) => new()
    {
        cbSize = Marshal.SizeOf<NativeMethods.NOTIFYICONDATA>(),
        hWnd = _hwnd,
        uID = 1,
        uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP,
        uCallbackMessage = NativeMethods.WM_TRAYICON,
        hIcon = LoadAppIcon(),
        szTip = tooltip.Length > 127 ? tooltip[..127] : tooltip,
        szInfo = string.Empty,
        szInfoTitle = string.Empty
    };

    private static IntPtr LoadAppIcon()
    {
        // Prefer the icon embedded in our own exe; fall back to the stock app icon.
        string? exe = Environment.ProcessPath;
        if (exe is not null)
        {
            IntPtr icon = NativeMethods.ExtractIcon(IntPtr.Zero, exe, 0);
            if (icon != IntPtr.Zero && icon != new IntPtr(1))
                return icon;
        }
        return NativeMethods.LoadIcon(IntPtr.Zero, NativeMethods.IDI_APPLICATION);
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, IntPtr uIdSubclass, IntPtr dwRefData)
    {
        if (msg == NativeMethods.WM_TRAYICON)
        {
            uint mouseMsg = (uint)(lParam.ToInt64() & 0xFFFF);
            if (mouseMsg is NativeMethods.WM_LBUTTONUP or NativeMethods.WM_RBUTTONUP)
            {
                RestoreFromTray();
                HideIcon();
                TrayActivated?.Invoke(this, EventArgs.Empty);
            }
            return IntPtr.Zero;
        }
        return NativeMethods.DefSubclassProc(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        HideIcon();
        if (_hwnd != IntPtr.Zero && _subclassProc is not null)
            NativeMethods.RemoveWindowSubclass(_hwnd, _subclassProc, IntPtr.Zero);
    }
}
