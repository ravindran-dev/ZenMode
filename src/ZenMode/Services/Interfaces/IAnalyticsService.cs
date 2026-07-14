using ZenMode.Models;

namespace ZenMode.Services.Interfaces;

public record DailyFocus(DateTime Date, double Minutes);

public record AnalyticsSummary(
    double TotalFocusHours,
    int SessionCount,
    int TotalAppsClosed,
    int TotalWebsitesBlocked,
    int TotalInterruptionsPrevented,
    double AvgCpuSavedPercent,
    double EstBatterySavedPercent,
    List<DailyFocus> Last14Days,
    List<(string App, int Count)> TopInterrupters);

/// <summary>Session persistence and aggregate queries for the Analytics page.</summary>
public interface IAnalyticsService
{
    Task<long> BeginSessionAsync(FocusSession session);
    Task CompleteSessionAsync(FocusSession session);
    Task LogEventAsync(SessionEvent evt);
    Task RecordInterruptionAsync(string processName);

    Task<AnalyticsSummary> GetSummaryAsync(int days = 30);
    Task<List<FocusSession>> GetRecentSessionsAsync(int count = 20);
}
