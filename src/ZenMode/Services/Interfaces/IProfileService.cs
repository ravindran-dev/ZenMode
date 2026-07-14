using ZenMode.Models;

namespace ZenMode.Services.Interfaces;

/// <summary>CRUD + import/export for focus profiles.</summary>
public interface IProfileService
{
    Task<List<FocusProfile>> GetAllAsync();
    Task<FocusProfile?> GetByIdAsync(int id);
    Task<FocusProfile> SaveAsync(FocusProfile profile);
    Task DeleteAsync(int id);

    Task<string> ExportAsync();                 // JSON of all profiles
    Task<int> ImportAsync(string json);         // returns number imported
}
