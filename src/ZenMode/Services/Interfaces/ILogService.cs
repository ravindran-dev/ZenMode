namespace ZenMode.Services.Interfaces;

/// <summary>Rolling local file logger (%LOCALAPPDATA%\ZenMode\logs).</summary>
public interface ILogService
{
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? ex = null);
    string LogDirectory { get; }
}
