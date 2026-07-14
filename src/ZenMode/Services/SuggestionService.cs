using System.Diagnostics;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

public sealed class SuggestionService : ISuggestionService
{
    private readonly IDatabaseService _db;
    private readonly IAppDetectionService _detection;

    public SuggestionService(IDatabaseService db, IAppDetectionService detection)
    {
        _db = db;
        _detection = detection;
    }

    public async Task<List<Suggestion>> GetSuggestionsAsync()
    {
        var suggestions = new List<Suggestion>();

        await AddInterrupterSuggestionsAsync(suggestions);
        AddMemoryHogSuggestions(suggestions);
        await AddLaunchPairSuggestionsAsync(suggestions);

        if (suggestions.Count == 0)
        {
            suggestions.Add(new Suggestion
            {
                Title = "You're all set",
                Body = "Run a few focus sessions and ZenMode will start spotting patterns worth optimising.",
                Glyph = "",
                Kind = SuggestionKind.Informational
            });
        }
        return suggestions;
    }

    /// <summary>"Discord has interrupted you 19 times this week."</summary>
    private async Task AddInterrupterSuggestionsAsync(List<Suggestion> suggestions)
    {
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT process_name, SUM(count) AS total FROM interruptions
            WHERE date >= $weekAgo
            GROUP BY process_name HAVING total >= 5
            ORDER BY total DESC LIMIT 3
            """;
        cmd.Parameters.AddWithValue("$weekAgo", DateTime.Today.AddDays(-7).ToString("yyyy-MM-dd"));
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            string app = reader.GetString(0);
            int count = reader.GetInt32(1);
            suggestions.Add(new Suggestion
            {
                Title = $"{app} keeps pulling you away",
                Body = $"{app} has interrupted you {count} times this week. Add it to your profile's close list?",
                Glyph = "",
                Kind = SuggestionKind.AddAppToCloseList,
                ActionPayload = app,
                ActionLabel = "Add to close list"
            });
        }
    }

    /// <summary>"Chrome consumes 3.4 GB while coding."</summary>
    private void AddMemoryHogSuggestions(List<Suggestion> suggestions)
    {
        var byName = Process.GetProcesses()
            .GroupBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                long bytes = 0;
                foreach (var p in g) { try { bytes += p.WorkingSet64; } catch { } p.Dispose(); }
                return (Name: g.Key, Gb: bytes / (1024.0 * 1024 * 1024));
            })
            .Where(x => x.Gb >= 2.0 && _detection.Categorize(x.Name) is AppCategory.Browser or AppCategory.Social or AppCategory.MediaPlayer)
            .OrderByDescending(x => x.Gb)
            .Take(2);

        foreach (var (name, gb) in byName)
        {
            suggestions.Add(new Suggestion
            {
                Title = $"{name} is using {gb:0.0} GB of RAM",
                Body = $"Consider closing {name} during focus sessions to free memory for your tools.",
                Glyph = "",
                Kind = SuggestionKind.AddAppToCloseList,
                ActionPayload = name,
                ActionLabel = "Add to close list"
            });
        }
    }

    /// <summary>"You usually open Docker after VS Code."</summary>
    private async Task AddLaunchPairSuggestionsAsync(List<Suggestion> suggestions)
    {
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT first_app, second_app, count FROM app_launch_pairs
            WHERE count >= 3 ORDER BY count DESC LIMIT 2
            """;
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            string first = reader.GetString(0);
            string second = reader.GetString(1);
            suggestions.Add(new Suggestion
            {
                Title = $"You usually open {second} after {first}",
                Body = $"Add {second} to your profile's launch list so it starts automatically.",
                Glyph = "",
                Kind = SuggestionKind.AddAppToLaunchList,
                ActionPayload = second,
                ActionLabel = "Add to launch list"
            });
        }
    }
}
