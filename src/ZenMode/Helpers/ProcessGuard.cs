using System.Diagnostics;
using ZenMode.Helpers;

namespace ZenMode.Helpers;

/// <summary>
/// Safety gate consulted before ZenMode closes, suspends, or re-prioritises any
/// process. A process must pass EVERY check here before it can be touched.
/// </summary>
public static class ProcessGuard
{
    /// <summary>
    /// Processes that must never be terminated, suspended, or re-prioritised,
    /// regardless of user configuration. Names are compared case-insensitively
    /// without the .exe extension.
    /// </summary>
    private static readonly HashSet<string> ProtectedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "system", "idle", "registry", "smss", "csrss", "wininit", "winlogon",
        "services", "lsass", "svchost", "fontdrvhost", "dwm", "explorer",
        "sihost", "taskhostw", "ctfmon", "conhost", "runtimebroker",
        "searchhost", "searchindexer", "startmenuexperiencehost",
        "shellexperiencehost", "textinputhost", "applicationframehost",
        "securityhealthservice", "securityhealthsystray", "msmpeng",
        "nissrv", "mpdefendercoreservice", "audiodg", "spoolsv",
        "wudfhost", "dllhost", "wmiprvse", "memcompression",
        "zenmode" // never operate on ourselves
    };

    /// <summary>True when the process may be safely closed / suspended / re-prioritised.</summary>
    public static bool IsSafeToModify(Process process)
    {
        try
        {
            if (ProtectedNames.Contains(process.ProcessName))
                return false;

            // Session 0 hosts services and system components.
            if (process.SessionId == 0)
                return false;

            // Anything living under %WINDIR% is treated as part of the OS.
            string? path = TryGetPath(process);
            if (path is not null)
            {
                string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                if (path.StartsWith(windir, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // Kernel-flagged critical processes bug-check the machine if killed.
            IntPtr handle = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, process.Id);
            if (handle != IntPtr.Zero)
            {
                try
                {
                    if (NativeMethods.IsProcessCritical(handle, out bool critical) && critical)
                        return false;
                }
                finally
                {
                    NativeMethods.CloseHandle(handle);
                }
            }

            return true;
        }
        catch
        {
            // If we cannot fully evaluate a process, we do not touch it.
            return false;
        }
    }

    private static string? TryGetPath(Process process)
    {
        try { return process.MainModule?.FileName; }
        catch { return null; } // access denied ⇒ almost certainly a system process
    }
}
