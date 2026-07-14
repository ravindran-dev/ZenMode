using System.Diagnostics;
using System.Text;
using ZenMode.Helpers;
using ZenMode.Models;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

public sealed class ProcessService : IProcessService
{
    private static readonly string[] UnsavedMarkers = ["*", "●", "•", " - Modified"];

    private readonly ILogService _log;

    public ProcessService(ILogService log) => _log = log;

    // ------------------------------------------------------------------
    // Enumeration
    // ------------------------------------------------------------------

    public Task<List<ProcessInfo>> GetRunningProcessesAsync() => Task.Run(() =>
    {
        var list = new List<ProcessInfo>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    list.Add(new ProcessInfo
                    {
                        Id = p.Id,
                        Name = p.ProcessName,
                        WindowTitle = string.IsNullOrWhiteSpace(p.MainWindowTitle) ? null : p.MainWindowTitle,
                        MemoryMb = p.WorkingSet64 / (1024.0 * 1024.0),
                        HasVisibleWindow = p.MainWindowHandle != IntPtr.Zero,
                        IsSafeToModify = ProcessGuard.IsSafeToModify(p),
                        ExecutablePath = TryGetPath(p)
                    });
                }
                catch { /* process exited or access denied */ }
            }
        }
        return list.OrderByDescending(x => x.MemoryMb).ToList();
    });

    public bool IsProcessRunning(string processName)
    {
        var procs = Process.GetProcessesByName(processName);
        foreach (var p in procs) p.Dispose();
        return procs.Length > 0;
    }

    // ------------------------------------------------------------------
    // Graceful close with unsaved-work protection
    // ------------------------------------------------------------------

    public async Task<CloseResult> CloseGracefullyAsync(ManagedApp app, bool force = false)
    {
        string name = string.IsNullOrWhiteSpace(app.ProcessName) ? app.Name : app.ProcessName;
        var processes = Process.GetProcessesByName(name);
        if (processes.Length == 0)
            return new CloseResult(name, CloseOutcome.NotRunning, null);

        try
        {
            var record = new ClosedAppRecord
            {
                Name = app.Name,
                ProcessName = name,
                ExecutablePath = TryGetPath(processes[0]) ?? app.ExecutablePath
            };

            foreach (var process in processes)
            {
                if (!ProcessGuard.IsSafeToModify(process))
                {
                    _log.Warn($"Refused to close protected process '{process.ProcessName}' (pid {process.Id}).");
                    return new CloseResult(name, CloseOutcome.SkippedProtected, null);
                }

                if (!force && app.ProtectUnsavedWork && HasUnsavedWorkMarker(process))
                {
                    _log.Info($"'{name}' appears to have unsaved work — asking the user instead of closing.");
                    return new CloseResult(name, CloseOutcome.SkippedUnsavedWork, null);
                }
            }

            // Remember window placement so we can restore it after the session.
            record.Placement = CapturePlacement(processes[0]);

            bool anyClosed = false;
            foreach (var process in processes)
            {
                // Step 1: polite WM_CLOSE to every top-level window of the process.
                PostCloseToWindows(process.Id);

                if (await WaitForExitAsync(process, TimeSpan.FromSeconds(5)))
                {
                    anyClosed = true;
                    continue;
                }

                // Step 2: CloseMainWindow (delivers to the main window's queue).
                try { process.CloseMainWindow(); } catch { }
                if (await WaitForExitAsync(process, TimeSpan.FromSeconds(5)))
                {
                    anyClosed = true;
                    continue;
                }

                if (force)
                {
                    // User explicitly confirmed losing the work.
                    process.Kill(entireProcessTree: true);
                    await WaitForExitAsync(process, TimeSpan.FromSeconds(5));
                    anyClosed = true;
                }
                else
                {
                    // The app is holding on (likely a save prompt) — respect it.
                    _log.Info($"'{name}' did not exit after WM_CLOSE; leaving it running.");
                    return new CloseResult(name, CloseOutcome.SkippedUnsavedWork, null);
                }
            }

            return anyClosed
                ? new CloseResult(name, CloseOutcome.Closed, record)
                : new CloseResult(name, CloseOutcome.Failed, null);
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to close '{name}'.", ex);
            return new CloseResult(name, CloseOutcome.Failed, null);
        }
        finally
        {
            foreach (var p in processes) p.Dispose();
        }
    }

    private static bool HasUnsavedWorkMarker(Process process)
    {
        try
        {
            string title = process.MainWindowTitle;
            if (string.IsNullOrEmpty(title)) return false;
            // Editors conventionally prefix/suffix dirty documents with * or ●.
            return UnsavedMarkers.Any(m =>
                title.StartsWith(m, StringComparison.Ordinal) ||
                title.Contains(m + " ") ||
                title.EndsWith(m, StringComparison.Ordinal));
        }
        catch { return false; }
    }

    private static void PostCloseToWindows(int processId)
    {
        NativeMethods.EnumWindows((hWnd, _) =>
        {
            NativeMethods.GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == processId && NativeMethods.IsWindowVisible(hWnd))
                NativeMethods.PostMessage(hWnd, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
    }

    private static async Task<bool> WaitForExitAsync(Process process, TimeSpan timeout)
    {
        try
        {
            using var cts = new CancellationTokenSource(timeout);
            await process.WaitForExitAsync(cts.Token);
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch { return true; } // process already gone
    }

    private static WindowPlacementRecord? CapturePlacement(Process process)
    {
        try
        {
            IntPtr hWnd = process.MainWindowHandle;
            if (hWnd == IntPtr.Zero) return null;
            var wp = new NativeMethods.WINDOWPLACEMENT
            {
                Length = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.WINDOWPLACEMENT>()
            };
            if (!NativeMethods.GetWindowPlacement(hWnd, ref wp)) return null;
            return new WindowPlacementRecord
            {
                ShowCmd = wp.ShowCmd,
                Left = wp.NormalPosition.Left,
                Top = wp.NormalPosition.Top,
                Right = wp.NormalPosition.Right,
                Bottom = wp.NormalPosition.Bottom
            };
        }
        catch { return null; }
    }

    // ------------------------------------------------------------------
    // Priority / affinity
    // ------------------------------------------------------------------

    public List<PriorityChangeRecord> ReduceBackgroundPriority(
        IReadOnlyCollection<string> foregroundProcessNames, bool limitAffinity)
    {
        var undo = new List<PriorityChangeRecord>();
        var keep = new HashSet<string>(foregroundProcessNames, StringComparer.OrdinalIgnoreCase);

        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (keep.Contains(p.ProcessName)) continue;
                    if (!ProcessGuard.IsSafeToModify(p)) continue;
                    // Only demote things that actually compete for the CPU.
                    if (p.PriorityClass is ProcessPriorityClass.Idle or ProcessPriorityClass.BelowNormal) continue;
                    if (p.MainWindowHandle == IntPtr.Zero && p.WorkingSet64 < 100 * 1024 * 1024) continue;

                    var rec = new PriorityChangeRecord
                    {
                        ProcessId = p.Id,
                        ProcessName = p.ProcessName,
                        OriginalPriorityClass = (int)p.PriorityClass,
                        OriginalAffinityMask = (long)p.ProcessorAffinity
                    };

                    p.PriorityClass = ProcessPriorityClass.BelowNormal;

                    if (limitAffinity && Environment.ProcessorCount > 2)
                    {
                        // Confine background work to the lower half of the cores.
                        long half = (1L << (Environment.ProcessorCount / 2)) - 1;
                        p.ProcessorAffinity = (nint)half;
                        rec.AffinityChanged = true;
                    }

                    undo.Add(rec);
                }
                catch { /* exited or access denied — skip */ }
            }
        }

        _log.Info($"Reduced priority of {undo.Count} background processes.");
        return undo;
    }

    public void RestorePriority(IEnumerable<PriorityChangeRecord> records)
    {
        foreach (var rec in records)
        {
            try
            {
                using var p = Process.GetProcessById(rec.ProcessId);
                // Same pid could have been recycled — verify identity by name.
                if (!p.ProcessName.Equals(rec.ProcessName, StringComparison.OrdinalIgnoreCase)) continue;
                p.PriorityClass = (ProcessPriorityClass)rec.OriginalPriorityClass;
                if (rec.AffinityChanged)
                    p.ProcessorAffinity = (nint)rec.OriginalAffinityMask;
            }
            catch { /* process ended during the session */ }
        }
    }

    // ------------------------------------------------------------------
    // Suspension (NtSuspendProcess)
    // ------------------------------------------------------------------

    public bool SuspendProcess(int processId) => ChangeSuspension(processId, suspend: true);
    public bool ResumeProcess(int processId) => ChangeSuspension(processId, suspend: false);

    private bool ChangeSuspension(int processId, bool suspend)
    {
        try
        {
            using var p = Process.GetProcessById(processId);
            if (!ProcessGuard.IsSafeToModify(p)) return false;

            IntPtr handle = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_SUSPEND_RESUME, false, processId);
            if (handle == IntPtr.Zero) return false;
            try
            {
                int status = suspend
                    ? NativeMethods.NtSuspendProcess(handle)
                    : NativeMethods.NtResumeProcess(handle);
                return status == 0;
            }
            finally
            {
                NativeMethods.CloseHandle(handle);
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Suspend/resume failed for pid {processId}.", ex);
            return false;
        }
    }

    private static string? TryGetPath(Process p)
    {
        try { return p.MainModule?.FileName; }
        catch { return null; }
    }
}
