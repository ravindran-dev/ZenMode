using System.Diagnostics;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

/// <summary>
/// Polls the process list every 10 seconds to (a) offer Auto Focus when an IDE
/// starts, and (b) surface distracting apps (games / social / streaming) that
/// could be closed. Polling is cheap (one snapshot of process names) and avoids
/// requiring an elevated ETW session.
/// </summary>
public sealed class AppDetectionService : IAppDetectionService
{
    private static readonly Dictionary<string, AppCategory> KnownApps = new(StringComparer.OrdinalIgnoreCase)
    {
        // Development — triggers Auto Focus.
        ["code"] = AppCategory.Development,
        ["devenv"] = AppCategory.Development,
        ["cursor"] = AppCategory.Development,
        ["idea64"] = AppCategory.Development,
        ["pycharm64"] = AppCategory.Development,
        ["webstorm64"] = AppCategory.Development,
        ["rider64"] = AppCategory.Development,
        ["clion64"] = AppCategory.Development,
        ["studio64"] = AppCategory.Development, // Android Studio
        ["rustrover64"] = AppCategory.Development,
        ["goland64"] = AppCategory.Development,

        // Social.
        ["discord"] = AppCategory.Social,
        ["whatsapp"] = AppCategory.Social,
        ["telegram"] = AppCategory.Social,
        ["slack"] = AppCategory.Social,
        ["signal"] = AppCategory.Social,

        // Games / launchers.
        ["steam"] = AppCategory.Game,
        ["epicgameslauncher"] = AppCategory.Game,
        ["riotclientservices"] = AppCategory.Game,
        ["battle.net"] = AppCategory.Game,
        ["xboxpcapp"] = AppCategory.Game,
        ["gamingservices"] = AppCategory.Game,

        // Media.
        ["spotify"] = AppCategory.MediaPlayer,
        ["vlc"] = AppCategory.MediaPlayer,
        ["wmplayer"] = AppCategory.MediaPlayer,
        ["itunes"] = AppCategory.MediaPlayer,

        // Streaming.
        ["obs64"] = AppCategory.Streaming,
        ["streamlabs obs"] = AppCategory.Streaming,

        // Browsers.
        ["chrome"] = AppCategory.Browser,
        ["msedge"] = AppCategory.Browser,
        ["firefox"] = AppCategory.Browser,
        ["brave"] = AppCategory.Browser,

        // Office.
        ["winword"] = AppCategory.Office,
        ["excel"] = AppCategory.Office,
        ["powerpnt"] = AppCategory.Office,
        ["outlook"] = AppCategory.Office,
        ["onenote"] = AppCategory.Office
    };

    private static readonly Dictionary<string, string> IdeDisplayNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["code"] = "Visual Studio Code",
        ["devenv"] = "Visual Studio",
        ["cursor"] = "Cursor",
        ["idea64"] = "IntelliJ IDEA",
        ["pycharm64"] = "PyCharm",
        ["webstorm64"] = "WebStorm",
        ["rider64"] = "Rider",
        ["clion64"] = "CLion",
        ["studio64"] = "Android Studio",
        ["rustrover64"] = "RustRover",
        ["goland64"] = "GoLand"
    };

    private readonly ILogService _log;
    private Timer? _timer;
    private HashSet<string> _previousProcesses = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _alreadyPrompted = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _lastDistractionAlert = DateTime.MinValue;

    public event EventHandler<string>? DevelopmentAppDetected;
    public event EventHandler<List<ProcessInfo>>? DistractionsDetected;

    public AppDetectionService(ILogService log) => _log = log;

    public void Start()
    {
        _timer ??= new Timer(_ => Scan(), null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10));
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    public AppCategory Categorize(string processName) =>
        KnownApps.TryGetValue(processName, out var category) ? category : AppCategory.Unknown;

    private void Scan()
    {
        try
        {
            var processes = Process.GetProcesses();
            var current = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var distractions = new List<ProcessInfo>();

            foreach (var p in processes)
            {
                using (p)
                {
                    current.Add(p.ProcessName);
                    var category = Categorize(p.ProcessName);
                    if (category is AppCategory.Game or AppCategory.Social or AppCategory.MediaPlayer or AppCategory.Streaming)
                    {
                        distractions.Add(new ProcessInfo
                        {
                            Id = p.Id,
                            Name = p.ProcessName,
                            Category = category,
                            MemoryMb = p.WorkingSet64 / (1024.0 * 1024.0)
                        });
                    }
                }
            }

            // Newly started IDE → suggest a coding session (once per IDE per app run).
            foreach (var name in current.Except(_previousProcesses))
            {
                if (Categorize(name) == AppCategory.Development && _alreadyPrompted.Add(name))
                {
                    string display = IdeDisplayNames.GetValueOrDefault(name, name);
                    _log.Info($"IDE detected: {display} — offering Auto Focus.");
                    DevelopmentAppDetected?.Invoke(this, display);
                }
            }

            // Distraction alert at most every 30 minutes.
            if (distractions.Count > 0 && DateTime.Now - _lastDistractionAlert > TimeSpan.FromMinutes(30))
            {
                _lastDistractionAlert = DateTime.Now;
                DistractionsDetected?.Invoke(this, distractions
                    .GroupBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .ToList());
            }

            _previousProcesses = current;
        }
        catch (Exception ex)
        {
            _log.Error("App detection scan failed.", ex);
        }
    }

    public void Dispose() => Stop();
}
