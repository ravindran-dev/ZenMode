using Microsoft.Data.Sqlite;

namespace ZenMode.Services.Interfaces;

/// <summary>Owns the SQLite database file, schema migration and connections.</summary>
public interface IDatabaseService
{
    /// <summary>Creates the schema if needed. Must be called once at startup.</summary>
    Task InitializeAsync();

    SqliteConnection OpenConnection();

    string DatabasePath { get; }
}
