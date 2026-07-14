using ZenMode.Services.Interfaces;
using Microsoft.Data.Sqlite;

namespace ZenMode.Services;

public sealed class DatabaseService : IDatabaseService
{
    private readonly ILogService _log;

    public string DatabasePath { get; }

    public DatabaseService(ILogService log)
    {
        _log = log;
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZenMode");
        Directory.CreateDirectory(dir);
        DatabasePath = Path.Combine(dir, "zenmode.db");
    }

    public SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection($"Data Source={DatabasePath}");
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    public async Task InitializeAsync()
    {
        await using var conn = OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS profiles (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                name        TEXT NOT NULL,
                json        TEXT NOT NULL,
                created_at  TEXT NOT NULL,
                updated_at  TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS sessions (
                id                        INTEGER PRIMARY KEY AUTOINCREMENT,
                profile_id                INTEGER NOT NULL,
                profile_name              TEXT NOT NULL,
                start_time                TEXT NOT NULL,
                end_time                  TEXT,
                planned_minutes           INTEGER NOT NULL DEFAULT 0,
                apps_closed               INTEGER NOT NULL DEFAULT 0,
                websites_blocked          INTEGER NOT NULL DEFAULT 0,
                interruptions_prevented   INTEGER NOT NULL DEFAULT 0,
                cpu_saved_percent         REAL NOT NULL DEFAULT 0,
                battery_saved_percent     REAL NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS session_events (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                session_id  INTEGER NOT NULL REFERENCES sessions(id) ON DELETE CASCADE,
                timestamp   TEXT NOT NULL,
                type        TEXT NOT NULL,
                detail      TEXT NOT NULL DEFAULT ''
            );
            CREATE INDEX IF NOT EXISTS ix_session_events_session ON session_events(session_id);

            CREATE TABLE IF NOT EXISTS interruptions (
                id            INTEGER PRIMARY KEY AUTOINCREMENT,
                date          TEXT NOT NULL,
                process_name  TEXT NOT NULL COLLATE NOCASE,
                count         INTEGER NOT NULL DEFAULT 1,
                UNIQUE(date, process_name)
            );

            CREATE TABLE IF NOT EXISTS app_launch_pairs (
                id         INTEGER PRIMARY KEY AUTOINCREMENT,
                first_app  TEXT NOT NULL COLLATE NOCASE,
                second_app TEXT NOT NULL COLLATE NOCASE,
                count      INTEGER NOT NULL DEFAULT 1,
                UNIQUE(first_app, second_app)
            );

            CREATE TABLE IF NOT EXISTS window_placements (
                exe        TEXT PRIMARY KEY COLLATE NOCASE,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS settings (
                key   TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            """;
        await cmd.ExecuteNonQueryAsync();
        _log.Info($"Database initialised at {DatabasePath}");
    }
}
