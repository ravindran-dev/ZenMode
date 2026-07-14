using ZenMode.Models;

namespace ZenMode.Services.Interfaces;

/// <summary>
/// Watches running processes to (a) categorise apps (game / social / media /
/// dev) for smart-close offers, and (b) detect IDE launches for Auto Focus.
/// </summary>
public interface IAppDetectionService : IDisposable
{
    void Start();
    void Stop();

    /// <summary>Fired when a known IDE starts while no session is active.</summary>
    event EventHandler<string>? DevelopmentAppDetected;

    /// <summary>Fired when distracting apps (games/social/streaming) are found running.</summary>
    event EventHandler<List<ProcessInfo>>? DistractionsDetected;

    AppCategory Categorize(string processName);
}
