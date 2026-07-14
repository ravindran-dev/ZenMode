namespace ZenMode.Services.Interfaces;

/// <summary>Run-at-startup registration (HKCU Run key, Task Scheduler when elevated).</summary>
public interface IStartupService
{
    bool IsEnabled();
    void SetEnabled(bool enabled);
}
