using ZenMode.Helpers;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

/// <summary>
/// Implements <see cref="IGlobalHotkeyService"/> via RegisterHotKey + a window
/// subclass to intercept WM_HOTKEY. One id is used since ZenMode only ever
/// needs a single global shortcut (start/end focus).
/// </summary>
public sealed class GlobalHotkeyService : IGlobalHotkeyService
{
    private const int HotkeyId = 0xB001; // arbitrary app-private id

    private readonly ILogService _log;
    private IntPtr _hwnd;
    private NativeMethods.SubclassProc? _subclassProc; // kept alive for the native callback
    private bool _registered;

    public event EventHandler? HotkeyPressed;

    public GlobalHotkeyService(ILogService log) => _log = log;

    public void Attach(IntPtr hwnd)
    {
        _hwnd = hwnd;
        _subclassProc = WndProc;
        NativeMethods.SetWindowSubclass(_hwnd, _subclassProc, new IntPtr(1), IntPtr.Zero);
    }

    public void UpdateHotkey(string hotkeyText)
    {
        if (_hwnd == IntPtr.Zero) return;

        if (_registered)
        {
            NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
            _registered = false;
        }

        if (!TryParse(hotkeyText, out uint modifiers, out uint vk))
        {
            _log.Warn($"Could not parse hotkey '{hotkeyText}' — global shortcut disabled.");
            return;
        }

        _registered = NativeMethods.RegisterHotKey(_hwnd, HotkeyId, modifiers | NativeMethods.MOD_NOREPEAT, vk);
        if (_registered)
            _log.Info($"Global hotkey '{hotkeyText}' registered.");
        else
            _log.Warn($"Failed to register hotkey '{hotkeyText}' — it may already be claimed by another app.");
    }

    /// <summary>Parses strings like "Ctrl+Alt+F" into RegisterHotKey's modifier flags and virtual-key code.</summary>
    private static bool TryParse(string text, out uint modifiers, out uint vk)
    {
        modifiers = 0;
        vk = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var parts = text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return false;

        string keyPart = parts[^1];
        foreach (var part in parts[..^1])
        {
            modifiers |= part.ToLowerInvariant() switch
            {
                "ctrl" or "control" => NativeMethods.MOD_CONTROL,
                "alt" => NativeMethods.MOD_ALT,
                "shift" => NativeMethods.MOD_SHIFT,
                "win" or "windows" => NativeMethods.MOD_WIN,
                _ => 0u
            };
        }

        if (keyPart.Length == 1 && char.IsLetterOrDigit(keyPart[0]))
        {
            vk = char.ToUpperInvariant(keyPart[0]);
            return modifiers != 0;
        }

        // F1-F24
        if (keyPart.Length is 2 or 3 && keyPart[0] is 'F' or 'f' && int.TryParse(keyPart[1..], out int fn) && fn is >= 1 and <= 24)
        {
            vk = (uint)(0x70 + (fn - 1)); // VK_F1 = 0x70
            return modifiers != 0;
        }

        return false;
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, IntPtr uIdSubclass, IntPtr dwRefData)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
            return IntPtr.Zero;
        }
        return NativeMethods.DefSubclassProc(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_registered)
            NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
        if (_hwnd != IntPtr.Zero && _subclassProc is not null)
            NativeMethods.RemoveWindowSubclass(_hwnd, _subclassProc, new IntPtr(1));
    }
}
