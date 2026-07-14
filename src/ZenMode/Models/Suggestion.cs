namespace ZenMode.Models;

/// <summary>An intelligent suggestion surfaced on the dashboard.</summary>
public class Suggestion
{
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Glyph { get; set; } = "";
    public SuggestionKind Kind { get; set; }

    /// <summary>Optional action payload, e.g. process name to add to a profile.</summary>
    public string? ActionPayload { get; set; }
    public string? ActionLabel { get; set; }
}

public enum SuggestionKind
{
    Informational,
    AddAppToCloseList,
    AddAppToLaunchList,
    AddWebsiteToBlockList,
    TakeBreakEarlier
}
