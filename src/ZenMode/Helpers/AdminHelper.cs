using System.Diagnostics;
using System.Security.Principal;

namespace ZenMode.Helpers;

public static class AdminHelper
{
    public static bool IsElevated
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>Relaunches ZenMode elevated. Returns false if the user declined the UAC prompt.</summary>
    public static bool RelaunchElevated()
    {
        try
        {
            string exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule!.FileName;
            Process.Start(new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas"
            });
            return true;
        }
        catch
        {
            return false; // UAC declined
        }
    }
}
