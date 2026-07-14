using System.Diagnostics;
using System.Text.Json;
using ZenMode.Helpers;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

public sealed class WorkspaceService : IWorkspaceService
{
    private readonly IDatabaseService _db;
    private readonly ILogService _log;

    public WorkspaceService(IDatabaseService db, ILogService log)
    {
        _db = db;
        _log = log;
    }

    public async Task<List<string>> LaunchWorkspaceAsync(IEnumerable<ManagedApp> apps, bool restoreWindowPositions)
    {
        var launched = new List<string>();
        foreach (var app in apps)
        {
            if (string.IsNullOrWhiteSpace(app.ExecutablePath)) continue;

            try
            {
                string processName = ToProcessName(app);
                if (!string.IsNullOrEmpty(processName) && Process.GetProcessesByName(processName) is { Length: > 0 } running)
                {
                    foreach (var p in running) p.Dispose();
                    _log.Info($"'{app.Name}' already running — skipping launch.");
                    continue;
                }

                var psi = new ProcessStartInfo
                {
                    FileName = app.ExecutablePath,
                    Arguments = app.LaunchArguments,
                    UseShellExecute = true // resolves PATH, app-paths and store aliases
                };
                if (!string.IsNullOrWhiteSpace(app.WorkingDirectory) && Directory.Exists(app.WorkingDirectory))
                    psi.WorkingDirectory = app.WorkingDirectory;

                var proc = Process.Start(psi);
                launched.Add(app.Name);
                _log.Info($"Launched '{app.Name}' ({app.ExecutablePath}).");

                if (restoreWindowPositions && proc is not null)
                    _ = RestorePlacementWhenReadyAsync(proc, processName);
            }
            catch (Exception ex)
            {
                _log.Error($"Failed to launch '{app.Name}'.", ex);
            }

            // Stagger launches slightly so heavy IDEs don't fight for disk at once.
            await Task.Delay(400);
        }
        return launched;
    }

    public async Task CaptureWindowPlacementsAsync(IEnumerable<string> processNames)
    {
        foreach (var name in processNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var procs = Process.GetProcessesByName(name);
                try
                {
                    var main = procs.FirstOrDefault(p => p.MainWindowHandle != IntPtr.Zero);
                    if (main is null) continue;

                    var wp = new NativeMethods.WINDOWPLACEMENT
                    {
                        Length = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.WINDOWPLACEMENT>()
                    };
                    if (!NativeMethods.GetWindowPlacement(main.MainWindowHandle, ref wp)) continue;

                    var record = new WindowPlacementRecord
                    {
                        ShowCmd = wp.ShowCmd,
                        Left = wp.NormalPosition.Left,
                        Top = wp.NormalPosition.Top,
                        Right = wp.NormalPosition.Right,
                        Bottom = wp.NormalPosition.Bottom
                    };
                    await SavePlacementAsync(name, record);
                }
                finally
                {
                    foreach (var p in procs) p.Dispose();
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"Could not capture window placement for '{name}': {ex.Message}");
            }
        }
    }

    public async Task RelaunchClosedAppsAsync(IEnumerable<ClosedAppRecord> apps)
    {
        foreach (var app in apps)
        {
            if (string.IsNullOrWhiteSpace(app.ExecutablePath) || !File.Exists(app.ExecutablePath))
            {
                _log.Warn($"Cannot relaunch '{app.Name}': executable path unknown.");
                continue;
            }
            try
            {
                var proc = Process.Start(new ProcessStartInfo(app.ExecutablePath) { UseShellExecute = true });
                _log.Info($"Relaunched '{app.Name}'.");

                if (app.Placement is not null && proc is not null)
                    _ = ApplyPlacementWhenReadyAsync(proc, app.Placement);
            }
            catch (Exception ex)
            {
                _log.Error($"Failed to relaunch '{app.Name}'.", ex);
            }
            await Task.Delay(400);
        }
    }

    public async Task RunScriptAsync(string scriptPath, string description)
    {
        if (string.IsNullOrWhiteSpace(scriptPath)) return;
        try
        {
            var psi = scriptPath.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase)
                ? new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\"")
                : new ProcessStartInfo(scriptPath) { UseShellExecute = true };
            psi.CreateNoWindow = true;

            using var proc = Process.Start(psi);
            if (proc is not null)
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
                await proc.WaitForExitAsync(cts.Token);
            }
            _log.Info($"Executed {description} script: {scriptPath}");
        }
        catch (OperationCanceledException)
        {
            _log.Warn($"{description} script timed out after 2 minutes: {scriptPath}");
        }
        catch (Exception ex)
        {
            _log.Error($"{description} script failed: {scriptPath}", ex);
        }
    }

    // ------------------------------------------------------------------
    // Window placement persistence
    // ------------------------------------------------------------------

    private async Task RestorePlacementWhenReadyAsync(Process proc, string processName)
    {
        var record = await LoadPlacementAsync(processName);
        if (record is not null)
            await ApplyPlacementWhenReadyAsync(proc, record);
    }

    private async Task ApplyPlacementWhenReadyAsync(Process proc, WindowPlacementRecord record)
    {
        try
        {
            // Wait up to 15 s for the app to create its main window.
            for (int i = 0; i < 30; i++)
            {
                await Task.Delay(500);
                proc.Refresh();
                if (proc.HasExited) return;
                if (proc.MainWindowHandle != IntPtr.Zero) break;
            }
            if (proc.MainWindowHandle == IntPtr.Zero) return;

            var wp = new NativeMethods.WINDOWPLACEMENT
            {
                Length = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.WINDOWPLACEMENT>(),
                ShowCmd = record.ShowCmd == 0 ? NativeMethods.SW_SHOWNORMAL : record.ShowCmd,
                NormalPosition = new NativeMethods.RECT
                {
                    Left = record.Left, Top = record.Top, Right = record.Right, Bottom = record.Bottom
                }
            };
            NativeMethods.SetWindowPlacement(proc.MainWindowHandle, ref wp);
        }
        catch (Exception ex)
        {
            _log.Warn($"Window placement restore failed: {ex.Message}");
        }
    }

    private async Task SavePlacementAsync(string exe, WindowPlacementRecord record)
    {
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO window_placements (exe, json, updated_at) VALUES ($exe, $json, $now)
            ON CONFLICT(exe) DO UPDATE SET json = $json, updated_at = $now
            """;
        cmd.Parameters.AddWithValue("$exe", exe);
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(record));
        cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<WindowPlacementRecord?> LoadPlacementAsync(string exe)
    {
        await using var conn = _db.OpenConnection();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT json FROM window_placements WHERE exe = $exe";
        cmd.Parameters.AddWithValue("$exe", exe);
        var json = await cmd.ExecuteScalarAsync() as string;
        if (json is null) return null;
        try { return JsonSerializer.Deserialize<WindowPlacementRecord>(json); }
        catch { return null; }
    }

    private static string ToProcessName(ManagedApp app)
    {
        if (!string.IsNullOrWhiteSpace(app.ProcessName)) return app.ProcessName;
        try { return Path.GetFileNameWithoutExtension(app.ExecutablePath); }
        catch { return string.Empty; }
    }
}
