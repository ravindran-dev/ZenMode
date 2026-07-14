using System.Text;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

/// <summary>
/// Minimal, dependency-free rolling file logger. One file per day, 14-day
/// retention, thread-safe via a lock — log volume in ZenMode is low enough
/// that a queue is unnecessary.
/// </summary>
public sealed class LogService : ILogService
{
    private readonly object _gate = new();

    public string LogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZenMode", "logs");

    public LogService()
    {
        Directory.CreateDirectory(LogDirectory);
        Prune();
    }

    public void Info(string message) => Write("INFO ", message);
    public void Warn(string message) => Write("WARN ", message);

    public void Error(string message, Exception? ex = null)
    {
        var sb = new StringBuilder(message);
        if (ex is not null)
            sb.Append(" | ").Append(ex.GetType().Name).Append(": ").Append(ex.Message)
              .AppendLine().Append(ex.StackTrace);
        Write("ERROR", sb.ToString());
    }

    private void Write(string level, string message)
    {
        try
        {
            string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
            lock (_gate)
                File.AppendAllText(CurrentFile(), line, Encoding.UTF8);
        }
        catch
        {
            // Logging must never take the app down.
        }
    }

    private string CurrentFile() =>
        Path.Combine(LogDirectory, $"zenmode-{DateTime.Now:yyyyMMdd}.log");

    private void Prune()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(LogDirectory, "zenmode-*.log"))
                if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-14))
                    File.Delete(file);
        }
        catch { /* best effort */ }
    }
}
