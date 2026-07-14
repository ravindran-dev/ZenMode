using System.Text.Json;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

public sealed class ProfileService : IProfileService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = false };

    private readonly IDatabaseService _db;
    private readonly ILogService _log;

    public ProfileService(IDatabaseService db, ILogService log)
    {
        _db = db;
        _log = log;
    }

    public async Task<List<FocusProfile>> GetAllAsync()
    {
        var result = new List<FocusProfile>();
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, json FROM profiles ORDER BY name";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var profile = Deserialize(reader.GetString(1));
            if (profile is null) continue;
            profile.Id = reader.GetInt32(0);
            result.Add(profile);
        }

        if (result.Count == 0)
        {
            // First run: seed the built-in profiles.
            foreach (var p in FocusProfile.Defaults)
                result.Add(await SaveAsync(p));
            _log.Info($"Seeded {result.Count} default profiles.");
        }

        return result;
    }

    public async Task<FocusProfile?> GetByIdAsync(int id)
    {
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT json FROM profiles WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        var json = await cmd.ExecuteScalarAsync() as string;
        if (json is null) return null;
        var profile = Deserialize(json);
        if (profile is not null) profile.Id = id;
        return profile;
    }

    public async Task<FocusProfile> SaveAsync(FocusProfile profile)
    {
        profile.UpdatedAt = DateTime.UtcNow;
        var json = JsonSerializer.Serialize(profile, JsonOpts);

        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        if (profile.Id == 0)
        {
            cmd.CommandText = """
                INSERT INTO profiles (name, json, created_at, updated_at)
                VALUES ($name, $json, $now, $now);
                SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("$name", profile.Name);
            cmd.Parameters.AddWithValue("$json", json);
            cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
            profile.Id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }
        else
        {
            cmd.CommandText = """
                UPDATE profiles SET name = $name, json = $json, updated_at = $now
                WHERE id = $id
                """;
            cmd.Parameters.AddWithValue("$name", profile.Name);
            cmd.Parameters.AddWithValue("$json", json);
            cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
            cmd.Parameters.AddWithValue("$id", profile.Id);
            await cmd.ExecuteNonQueryAsync();
        }
        return profile;
    }

    public async Task DeleteAsync(int id)
    {
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM profiles WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<string> ExportAsync()
    {
        var all = await GetAllAsync();
        return JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true });
    }

    public async Task<int> ImportAsync(string json)
    {
        var profiles = JsonSerializer.Deserialize<List<FocusProfile>>(json)
            ?? throw new InvalidDataException("The file does not contain ZenMode profiles.");
        int imported = 0;
        foreach (var profile in profiles)
        {
            profile.Id = 0; // always insert as new
            await SaveAsync(profile);
            imported++;
        }
        _log.Info($"Imported {imported} profiles.");
        return imported;
    }

    private FocusProfile? Deserialize(string json)
    {
        try { return JsonSerializer.Deserialize<FocusProfile>(json); }
        catch (Exception ex)
        {
            _log.Error("Corrupt profile row skipped.", ex);
            return null;
        }
    }
}
