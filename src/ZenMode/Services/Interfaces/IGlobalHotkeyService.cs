namespace ZenMode.Services.Interfaces;

/// <summary>
/// Registers a single system-wide hotkey (default Ctrl+Alt+F) that toggles
/// Focus Mode without needing ZenMode's window to have focus — the
/// keyboard-first control path for accessibility and quick laptop control.
/// </summary>
public interface IGlobalHotkeyService : IDisposable
{
    /// <summary>Attaches to the main window and registers the hotkey from the current settings.</summary>
    void Attach(IntPtr hwnd);

    /// <summary>Re-parses and re-registers the hotkey (call after the user changes it in Settings).</summary>
    void UpdateHotkey(string hotkeyText);

    /// <summary>Fired when the registered hotkey is pressed anywhere in Windows.</summary>
    event EventHandler? HotkeyPressed;
}
