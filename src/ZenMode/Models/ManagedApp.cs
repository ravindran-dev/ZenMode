namespace ZenMode.Models;

/// <summary>An application ZenMode launches or closes on behalf of a profile.</summary>
public class ManagedApp
{
    public string Name { get; set; } = string.Empty;

    /// <summary>Process name (without .exe) used to find running instances to close.</summary>
    public string ProcessName { get; set; } = string.Empty;

    /// <summary>Full path or PATH-resolvable command used to launch the app.</summary>
    public string ExecutablePath { get; set; } = string.Empty;

    public string LaunchArguments { get; set; } = string.Empty;

    /// <summary>Working directory / project folder opened with the app.</summary>
    public string WorkingDirectory { get; set; } = string.Empty;

    /// <summary>When true, a running instance with unsaved-work markers is never force-closed.</summary>
    public bool ProtectUnsavedWork { get; set; } = true;
}
