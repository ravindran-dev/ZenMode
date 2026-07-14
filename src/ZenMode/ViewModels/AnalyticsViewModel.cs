using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.ViewModels;

public partial class SessionRow : ObservableObject
{
    public string ProfileName { get; init; } = string.Empty;
    public string When { get; init; } = string.Empty;
    public string Duration { get; init; } = string.Empty;
    public int AppsClosed { get; init; }
    public int WebsitesBlocked { get; init; }
    public int Interruptions { get; init; }
}

public partial class AnalyticsViewModel : ObservableObject
{
    private readonly IAnalyticsService _analytics;

    [ObservableProperty] private string _totalFocusText = "0 h";
    [ObservableProperty] private string _sessionCountText = "0";
    [ObservableProperty] private string _appsClosedText = "0";
    [ObservableProperty] private string _sitesBlockedText = "0";
    [ObservableProperty] private string _interruptionsText = "0";
    [ObservableProperty] private string _cpuSavedText = "0%";
    [ObservableProperty] private string _batterySavedText = "0%";
    [ObservableProperty] private bool _isLoading;

    /// <summary>Focus minutes per day for the last 14 days — bound to the bar chart.</summary>
    public ObservableCollection<double> DailyMinutes { get; } = [];
    public ObservableCollection<string> DailyLabels { get; } = [];
    public ObservableCollection<SessionRow> RecentSessions { get; } = [];
    public ObservableCollection<string> TopInterrupters { get; } = [];

    public AnalyticsViewModel(IAnalyticsService analytics) => _analytics = analytics;

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var summary = await _analytics.GetSummaryAsync();

            TotalFocusText = $"{summary.TotalFocusHours:0.#} h";
            SessionCountText = summary.SessionCount.ToString();
            AppsClosedText = summary.TotalAppsClosed.ToString();
            SitesBlockedText = summary.TotalWebsitesBlocked.ToString();
            InterruptionsText = summary.TotalInterruptionsPrevented.ToString();
            CpuSavedText = $"{summary.AvgCpuSavedPercent:0.#}%";
            BatterySavedText = $"{summary.EstBatterySavedPercent:0.#}%";

            DailyMinutes.Clear();
            DailyLabels.Clear();
            foreach (var day in summary.Last14Days)
            {
                DailyMinutes.Add(Math.Round(day.Minutes, 0));
                DailyLabels.Add(day.Date.ToString("dd MMM"));
            }

            TopInterrupters.Clear();
            foreach (var (app, count) in summary.TopInterrupters)
                TopInterrupters.Add($"{app} — {count} interruptions");

            RecentSessions.Clear();
            foreach (var s in await _analytics.GetRecentSessionsAsync())
            {
                RecentSessions.Add(new SessionRow
                {
                    ProfileName = s.ProfileName,
                    When = s.StartTimeUtc.ToLocalTime().ToString("ddd dd MMM, HH:mm"),
                    Duration = s.EndTimeUtc is null ? "active" : FormatDuration(s.Duration),
                    AppsClosed = s.AppsClosed,
                    WebsitesBlocked = s.WebsitesBlocked,
                    Interruptions = s.InterruptionsPrevented
                });
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static string FormatDuration(TimeSpan span) =>
        span.TotalHours >= 1 ? $"{(int)span.TotalHours} h {span.Minutes} min" : $"{span.Minutes} min";
}
