using System.Text.Json;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

public sealed class SettingsService : ISettingsService
{
    private const string Key = "app_settings";

    private readonly IDatabaseService _db;
    private AppSettings? _cache;

    public event EventHandler<AppSettings>? SettingsChanged;

    public SettingsService(IDatabaseService db) => _db = db;

    public async Task<AppSettings> GetAsync()
    {
        if (_cache is not null) return _cache;

        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM settings WHERE key = $key";
        cmd.Parameters.AddWithValue("$key", Key);
        var json = await cmd.ExecuteScalarAsync() as string;

        _cache = json is null
            ? new AppSettings()
            : JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        return _cache;
    }

    public async Task SaveAsync(AppSettings settings)
    {
        _cache = settings;
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO settings (key, value) VALUES ($key, $value)
            ON CONFLICT(key) DO UPDATE SET value = $value
            """;
        cmd.Parameters.AddWithValue("$key", Key);
        cmd.Parameters.AddWithValue("$value", JsonSerializer.Serialize(settings));
        await cmd.ExecuteNonQueryAsync();
        SettingsChanged?.Invoke(this, settings);
    }
}
