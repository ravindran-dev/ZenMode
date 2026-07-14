namespace ZenMode.Services.Interfaces;

public record PowerScheme(Guid Id, string Name);

/// <summary>Power plan switching via powrprof.dll.</summary>
public interface IPowerPlanService
{
    Guid? GetActiveScheme();
    List<PowerScheme> EnumerateSchemes();

    /// <summary>
    /// Activates the requested plan ("HighPerformance" / "UltimatePerformance").
    /// Creates Ultimate Performance by duplication when it is not exposed on this
    /// edition of Windows. Returns the GUID that was active before the switch.
    /// </summary>
    Guid? ActivatePlan(string planKind);

    void ActivateScheme(Guid scheme);
}
