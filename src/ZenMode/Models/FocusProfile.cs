using CommunityToolkit.Mvvm.ComponentModel;

namespace ZenMode.Models;

/// <summary>
/// A named, user-editable configuration describing everything ZenMode should do
/// when a focus session starts with this profile.
/// </summary>
public partial class FocusProfile : ObservableObject
{
    [ObservableProperty] private int _id;
    [ObservableProperty] private string _name = "New Profile";
    [ObservableProperty] private string _glyph = ""; // Segoe Fluent icon glyph (Contact)
    [ObservableProperty] private string _description = string.Empty;

    /// <summary>Apps launched when the session starts.</summary>
    public List<ManagedApp> AppsToLaunch { get; set; } = [];

    /// <summary>Apps gracefully closed when the session starts.</summary>
    public List<ManagedApp> AppsToClose { get; set; } = [];

    /// <summary>Domains written into the hosts file for the session duration.</summary>
    public List<string> BlockedWebsites { get; set; } = [];

    // --- CPU optimisation -------------------------------------------------
    [ObservableProperty] private bool _reduceBackgroundPriority = true;
    [ObservableProperty] private bool _limitBackgroundAffinity;
    [ObservableProperty] private bool _suspendBackgroundApps;

    // --- Power ------------------------------------------------------------
    /// <summary>One of: "None", "HighPerformance", "UltimatePerformance".</summary>
    [ObservableProperty] private string _powerPlan = "HighPerformance";

    // --- Notifications ------------------------------------------------------
    [ObservableProperty] private bool _enableDoNotDisturb = true;

    /// <summary>AppUserModelIds / app names whose toasts are muted for the session.</summary>
    public List<string> MutedNotificationApps { get; set; } = [];

    // --- Scripts ------------------------------------------------------------
    [ObservableProperty] private string _startupScript = string.Empty;
    [ObservableProperty] private string _endingScript = string.Empty;

    // --- Session behaviour ---------------------------------------------------
    /// <summary>0 = open-ended session.</summary>
    [ObservableProperty] private int _plannedMinutes;
    /// <summary>0 = no break reminders. Typical values: 25 / 50 / 90.</summary>
    [ObservableProperty] private int _breakIntervalMinutes = 50;
    [ObservableProperty] private bool _restoreClosedAppsOnEnd = true;
    [ObservableProperty] private bool _restoreWindowPositions = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public FocusProfile Clone()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(this);
        var clone = System.Text.Json.JsonSerializer.Deserialize<FocusProfile>(json)!;
        return clone;
    }

    /// <summary>Built-in profiles seeded on first run.</summary>
    public static IReadOnlyList<FocusProfile> Defaults =>
    [
        new()
        {
            Name = "Coding",
            Glyph = "",
            Description = "Deep-work profile for software development.",
            AppsToLaunch =
            [
                new ManagedApp { Name = "Visual Studio Code", ExecutablePath = "code", LaunchArguments = "" },
                new ManagedApp { Name = "Windows Terminal", ExecutablePath = "wt.exe" }
            ],
            AppsToClose =
            [
                new ManagedApp { Name = "Discord", ProcessName = "Discord" },
                new ManagedApp { Name = "Steam", ProcessName = "steam" },
                new ManagedApp { Name = "Spotify", ProcessName = "Spotify" },
                new ManagedApp { Name = "WhatsApp", ProcessName = "WhatsApp" },
                new ManagedApp { Name = "Telegram", ProcessName = "Telegram" }
            ],
            BlockedWebsites = ["youtube.com", "instagram.com", "reddit.com", "facebook.com", "x.com", "twitter.com", "twitch.tv"],
            MutedNotificationApps = ["Microsoft Teams", "Discord"],
            PowerPlan = "HighPerformance",
            BreakIntervalMinutes = 50
        },
        new()
        {
            Name = "Studying",
            Glyph = "",
            Description = "Reading, note taking and research without social media.",
            BlockedWebsites = ["youtube.com", "instagram.com", "reddit.com", "facebook.com", "x.com", "twitter.com", "twitch.tv", "netflix.com"],
            AppsToClose =
            [
                new ManagedApp { Name = "Discord", ProcessName = "Discord" },
                new ManagedApp { Name = "Spotify", ProcessName = "Spotify" }
            ],
            PowerPlan = "None",
            BreakIntervalMinutes = 25
        },
        new()
        {
            Name = "Presentation",
            Glyph = "",
            Description = "Mute everything while you present or record your screen.",
            EnableDoNotDisturb = true,
            PowerPlan = "HighPerformance",
            BreakIntervalMinutes = 0,
            AppsToClose =
            [
                new ManagedApp { Name = "Discord", ProcessName = "Discord" },
                new ManagedApp { Name = "Telegram", ProcessName = "Telegram" }
            ]
        },
        new()
        {
            Name = "Office Work",
            Glyph = "",
            Description = "Email and documents with distractions trimmed.",
            BlockedWebsites = ["reddit.com", "twitch.tv", "instagram.com"],
            PowerPlan = "None",
            BreakIntervalMinutes = 90
        }
    ];
}
