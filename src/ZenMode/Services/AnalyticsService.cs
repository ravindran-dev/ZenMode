using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

public sealed class AnalyticsService : IAnalyticsService
{
    private readonly IDatabaseService _db;

    public AnalyticsService(IDatabaseService db) => _db = db;

    public async Task<long> BeginSessionAsync(FocusSession session)
    {
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO sessions (profile_id, profile_name, start_time, planned_minutes)
            VALUES ($pid, $pname, $start, $planned);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$pid", session.ProfileId);
        cmd.Parameters.AddWithValue("$pname", session.ProfileName);
        cmd.Parameters.AddWithValue("$start", session.StartTimeUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$planned", session.PlannedMinutes);
        session.Id = Convert.ToInt64(await cmd.ExecuteScalarAsync());
        return session.Id;
    }

    public async Task CompleteSessionAsync(FocusSession session)
    {
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE sessions SET
                end_time = $end,
                apps_closed = $apps,
                websites_blocked = $sites,
                interruptions_prevented = $ints,
                cpu_saved_percent = $cpu,
                battery_saved_percent = $bat
            WHERE id = $id
            """;
        cmd.Parameters.AddWithValue("$end", (session.EndTimeUtc ?? DateTime.UtcNow).ToString("O"));
        cmd.Parameters.AddWithValue("$apps", session.AppsClosed);
        cmd.Parameters.AddWithValue("$sites", session.WebsitesBlocked);
        cmd.Parameters.AddWithValue("$ints", session.InterruptionsPrevented);
        cmd.Parameters.AddWithValue("$cpu", session.CpuSavedPercent);
        cmd.Parameters.AddWithValue("$bat", session.EstimatedBatterySavedPercent);
        cmd.Parameters.AddWithValue("$id", session.Id);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task LogEventAsync(SessionEvent evt)
    {
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO session_events (session_id, timestamp, type, detail)
            VALUES ($sid, $ts, $type, $detail)
            """;
        cmd.Parameters.AddWithValue("$sid", evt.SessionId);
        cmd.Parameters.AddWithValue("$ts", evt.TimestampUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$type", evt.Type.ToString());
        cmd.Parameters.AddWithValue("$detail", evt.Detail);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task RecordInterruptionAsync(string processName)
    {
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO interruptions (date, process_name, count)
            VALUES ($date, $name, 1)
            ON CONFLICT(date, process_name) DO UPDATE SET count = count + 1
            """;
        cmd.Parameters.AddWithValue("$date", DateTime.Now.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$name", processName);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<AnalyticsSummary> GetSummaryAsync(int days = 30)
    {
        await using var conn = _db.OpenConnection();
        string cutoff = DateTime.UtcNow.AddDays(-days).ToString("O");

        double totalHours = 0;
        int sessionCount = 0, appsClosed = 0, sitesBlocked = 0, interruptions = 0;
        double cpuSavedSum = 0, batterySavedSum = 0;

        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT start_time, end_time, apps_closed, websites_blocked,
                       interruptions_prevented, cpu_saved_percent, battery_saved_percent
                FROM sessions
                WHERE start_time >= $cutoff AND end_time IS NOT NULL
                """;
            cmd.Parameters.AddWithValue("$cutoff", cutoff);
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var start = DateTime.Parse(reader.GetString(0), null, System.Globalization.DateTimeStyles.RoundtripKind);
                var end = DateTime.Parse(reader.GetString(1), null, System.Globalization.DateTimeStyles.RoundtripKind);
                totalHours += (end - start).TotalHours;
                sessionCount++;
                appsClosed += reader.GetInt32(2);
                sitesBlocked += reader.GetInt32(3);
                interruptions += reader.GetInt32(4);
                cpuSavedSum += reader.GetDouble(5);
                batterySavedSum += reader.GetDouble(6);
            }
        }

        // Focus minutes per day for the last 14 days (chart data).
        var daily = new List<DailyFocus>();
        for (int i = 13; i >= 0; i--)
        {
            var day = DateTime.Today.AddDays(-i);
            daily.Add(new DailyFocus(day, 0));
        }
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT start_time, end_time FROM sessions
                WHERE end_time IS NOT NULL AND start_time >= $cutoff14
                """;
            cmd.Parameters.AddWithValue("$cutoff14", DateTime.UtcNow.AddDays(-14).ToString("O"));
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var start = DateTime.Parse(reader.GetString(0), null, System.Globalization.DateTimeStyles.RoundtripKind).ToLocalTime();
                var end = DateTime.Parse(reader.GetString(1), null, System.Globalization.DateTimeStyles.RoundtripKind).ToLocalTime();
                int idx = daily.FindIndex(d => d.Date.Date == start.Date);
                if (idx >= 0)
                    daily[idx] = daily[idx] with { Minutes = daily[idx].Minutes + (end - start).TotalMinutes };
            }
        }

        // Worst interrupters over the window.
        var topInterrupters = new List<(string, int)>();
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT process_name, SUM(count) AS total FROM interruptions
                WHERE date >= $dateCutoff
                GROUP BY process_name ORDER BY total DESC LIMIT 5
                """;
            cmd.Parameters.AddWithValue("$dateCutoff", DateTime.Today.AddDays(-days).ToString("yyyy-MM-dd"));
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                topInterrupters.Add((reader.GetString(0), reader.GetInt32(1)));
        }

        return new AnalyticsSummary(
            Math.Round(totalHours, 1),
            sessionCount,
            appsClosed,
            sitesBlocked,
            interruptions,
            sessionCount > 0 ? Math.Round(cpuSavedSum / sessionCount, 1) : 0,
            Math.Round(batterySavedSum, 1),
            daily,
            topInterrupters);
    }

    public async Task<List<FocusSession>> GetRecentSessionsAsync(int count = 20)
    {
        var sessions = new List<FocusSession>();
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, profile_id, profile_name, start_time, end_time, planned_minutes,
                   apps_closed, websites_blocked, interruptions_prevented,
                   cpu_saved_percent, battery_saved_percent
            FROM sessions ORDER BY start_time DESC LIMIT $count
            """;
        cmd.Parameters.AddWithValue("$count", count);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            sessions.Add(new FocusSession
            {
                Id = reader.GetInt64(0),
                ProfileId = reader.GetInt32(1),
                ProfileName = reader.GetString(2),
                StartTimeUtc = DateTime.Parse(reader.GetString(3), null, System.Globalization.DateTimeStyles.RoundtripKind),
                EndTimeUtc = reader.IsDBNull(4) ? null : DateTime.Parse(reader.GetString(4), null, System.Globalization.DateTimeStyles.RoundtripKind),
                PlannedMinutes = reader.GetInt32(5),
                AppsClosed = reader.GetInt32(6),
                WebsitesBlocked = reader.GetInt32(7),
                InterruptionsPrevented = reader.GetInt32(8),
                CpuSavedPercent = reader.GetDouble(9),
                EstimatedBatterySavedPercent = reader.GetDouble(10)
            });
        }
        return sessions;
    }
}
