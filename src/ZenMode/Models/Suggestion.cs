using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace ZenMode.Models;

/// <summary>An intelligent suggestion surfaced on the dashboard.</summary>
public class Suggestion
{
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Glyph { get; set; } = "";
    public SuggestionKind Kind { get; set; }

    /// <summary>Optional action payload, e.g. process name to add to a profile.</summary>
    public string? ActionPayload { get; set; }
    public string? ActionLabel { get; set; }

    /// <summary>Accent colour for the card's left edge and icon, so the kind of insight reads at a glance.</summary>
    public Brush AccentBrush => Kind switch
    {
        SuggestionKind.AddAppToCloseList or SuggestionKind.AddWebsiteToBlockList
            => new SolidColorBrush(Color.FromArgb(255, 255, 140, 105)),
        SuggestionKind.TakeBreakEarlier => new SolidColorBrush(Color.FromArgb(255, 255, 185, 70)),
        SuggestionKind.AddAppToLaunchList => new SolidColorBrush(Color.FromArgb(255, 96, 205, 255)),
        _ => new SolidColorBrush(Color.FromArgb(255, 128, 128, 128))
    };
}

public enum SuggestionKind
{
    Informational,
    AddAppToCloseList,
    AddAppToLaunchList,
    AddWebsiteToBlockList,
    TakeBreakEarlier
}
