using System.Runtime.InteropServices;
using System.Text;
using ZenMode.Helpers;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

public sealed class PowerPlanService : IPowerPlanService
{
    private static readonly Guid HighPerformance = new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    private static readonly Guid UltimatePerformance = new("e9a42b02-d5df-448d-aa66-1dcd35c5f1f5");
    private static readonly Guid Balanced = new("381b4222-f694-41f0-9685-ff5bb260df2e");

    private readonly ILogService _log;

    public PowerPlanService(ILogService log) => _log = log;

    public Guid? GetActiveScheme()
    {
        if (NativeMethods.PowerGetActiveScheme(IntPtr.Zero, out IntPtr ptr) != 0 || ptr == IntPtr.Zero)
            return null;
        try { return Marshal.PtrToStructure<Guid>(ptr); }
        finally { Marshal.FreeHGlobal(ptr); }
    }

    public List<PowerScheme> EnumerateSchemes()
    {
        var schemes = new List<PowerScheme>();
        uint index = 0;
        while (true)
        {
            uint size = 16;
            var buffer = new byte[16];
            uint result = NativeMethods.PowerEnumerate(
                IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                NativeMethods.ACCESS_SCHEME, index, buffer, ref size);
            if (result != 0) break; // ERROR_NO_MORE_ITEMS terminates the walk

            var guid = new Guid(buffer);
            schemes.Add(new PowerScheme(guid, ReadFriendlyName(guid)));
            index++;
        }
        return schemes;
    }

    public Guid? ActivatePlan(string planKind)
    {
        Guid? previous = GetActiveScheme();

        Guid target = planKind switch
        {
            "UltimatePerformance" => FindOrCreateUltimate(),
            "HighPerformance" => HighPerformance,
            _ => Balanced
        };

        ActivateScheme(target);
        _log.Info($"Power plan switched to {planKind} ({target}); previous = {previous}.");
        return previous;
    }

    public void ActivateScheme(Guid scheme)
    {
        uint result = NativeMethods.PowerSetActiveScheme(IntPtr.Zero, in scheme);
        if (result != 0)
            _log.Warn($"PowerSetActiveScheme({scheme}) returned {result}.");
    }

    /// <summary>
    /// Ultimate Performance is hidden on non-Workstation editions; duplicating
    /// the canonical GUID materialises a usable copy (same as `powercfg -duplicatescheme`).
    /// </summary>
    private Guid FindOrCreateUltimate()
    {
        var existing = EnumerateSchemes()
            .FirstOrDefault(s => s.Name.Contains("Ultimate", StringComparison.OrdinalIgnoreCase));
        if (existing is not null) return existing.Id;

        uint result = NativeMethods.PowerDuplicateScheme(IntPtr.Zero, in UltimatePerformance, out IntPtr newGuidPtr);
        if (result == 0 && newGuidPtr != IntPtr.Zero)
        {
            try { return Marshal.PtrToStructure<Guid>(newGuidPtr); }
            finally { Marshal.FreeHGlobal(newGuidPtr); }
        }

        _log.Warn("Ultimate Performance unavailable; falling back to High Performance.");
        return HighPerformance;
    }

    private static string ReadFriendlyName(Guid scheme)
    {
        uint size = 0;
        NativeMethods.PowerReadFriendlyName(IntPtr.Zero, in scheme, IntPtr.Zero, IntPtr.Zero, null, ref size);
        if (size == 0) return scheme.ToString();

        var buffer = new byte[size];
        if (NativeMethods.PowerReadFriendlyName(IntPtr.Zero, in scheme, IntPtr.Zero, IntPtr.Zero, buffer, ref size) != 0)
            return scheme.ToString();
        return Encoding.Unicode.GetString(buffer).TrimEnd('\0');
    }
}
