using ZenMode.Models;

namespace ZenMode.Services.Interfaces;

/// <summary>
/// Mines session history and live telemetry for actionable insights:
/// frequent interrupters, memory-hungry apps, app-launch patterns.
/// </summary>
public interface ISuggestionService
{
    Task<List<Suggestion>> GetSuggestionsAsync();
}
