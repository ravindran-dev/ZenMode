using ZenMode.Models;

namespace ZenMode.Services.Interfaces;

/// <summary>Launches the profile's workspace apps and restores window positions.</summary>
public interface IWorkspaceService
{
    /// <summary>Launches every app in the list, skipping ones already running. Returns launched app names.</summary>
    Task<List<string>> LaunchWorkspaceAsync(IEnumerable<ManagedApp> apps, bool restoreWindowPositions);

    /// <summary>Captures window placements of the given processes into the placement store.</summary>
    Task CaptureWindowPlacementsAsync(IEnumerable<string> processNames);

    /// <summary>Relaunches apps that were closed at session start.</summary>
    Task RelaunchClosedAppsAsync(IEnumerable<ClosedAppRecord> apps);

    /// <summary>Runs a user script (PowerShell / cmd / exe) with a timeout. Never throws.</summary>
    Task RunScriptAsync(string scriptPath, string description);
}
