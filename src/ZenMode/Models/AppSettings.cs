namespace ZenMode.Models;

/// <summary>User preferences persisted in the SQLite settings table.</summary>
public class AppSettings
{
    public bool RunAtStartup { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public bool CloseToTray { get; set; }
    public bool AutoUpdateCheck { get; set; } = true;
    public bool AutoFocusPrompts { get; set; } = true;
    public bool SmartAppDetection { get; set; } = true;
    public bool BreakRemindersEnabled { get; set; } = true;
    public string Theme { get; set; } = "System"; // System | Light | Dark
    public string StartFocusHotkey { get; set; } = "Ctrl+Alt+F";
    public int DefaultProfileId { get; set; }
}
