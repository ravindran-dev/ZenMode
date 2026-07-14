using System.Diagnostics;
using ZenMode.Helpers;
using ZenMode.Services.Interfaces;
using Microsoft.Win32;

namespace ZenMode.Services;

/// <summary>
/// Run-at-startup via the per-user Run key; when the process is elevated it
/// registers a Task Scheduler task instead so startup also runs elevated
/// (needed for website blocking without a UAC prompt at logon).
/// </summary>
public sealed class StartupService : IStartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "ZenMode";
    private const string TaskName = "ZenMode Startup";

    private readonly ILogService _log;

    public StartupService(ILogService log) => _log = log;

    public bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        if (key?.GetValue(ValueName) is not null) return true;
        return TaskExists();
    }

    public void SetEnabled(bool enabled)
    {
        try
        {
            string exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule!.FileName;

            if (enabled)
            {
                if (AdminHelper.IsElevated)
                {
                    // schtasks is the supported command-line facade over the Task Scheduler API.
                    Run("schtasks.exe",
                        $"/Create /F /TN \"{TaskName}\" /TR \"\\\"{exe}\\\" --minimized\" /SC ONLOGON /RL HIGHEST");
                }
                else
                {
                    using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                    key.SetValue(ValueName, $"\"{exe}\" --minimized");
                }
                _log.Info("Run-at-startup enabled.");
            }
            else
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                    key.DeleteValue(ValueName, throwOnMissingValue: false);
                if (TaskExists())
                    Run("schtasks.exe", $"/Delete /F /TN \"{TaskName}\"");
                _log.Info("Run-at-startup disabled.");
            }
        }
        catch (Exception ex)
        {
            _log.Error("Failed to change run-at-startup state.", ex);
        }
    }

    private static bool TaskExists()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("schtasks.exe", $"/Query /TN \"{TaskName}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false
            });
            p!.WaitForExit(5000);
            return p.ExitCode == 0;
        }
        catch { return false; }
    }

    private static void Run(string file, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(file, args)
        {
            CreateNoWindow = true,
            UseShellExecute = false
        });
        p!.WaitForExit(10000);
    }
}
