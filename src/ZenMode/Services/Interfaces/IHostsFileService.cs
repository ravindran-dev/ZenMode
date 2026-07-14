namespace ZenMode.Services.Interfaces;

/// <summary>
/// Website blocking via the Windows hosts file. All ZenMode entries live inside
/// a clearly marked section so they can be removed atomically. A timestamped
/// backup of the original file is taken before the first modification.
/// </summary>
public interface IHostsFileService
{
    /// <summary>True when the current process can write the hosts file (requires elevation).</summary>
    bool CanModifyHostsFile { get; }

    /// <summary>Blocks the domains (plus www. variants) and flushes the DNS cache. Returns backup path.</summary>
    Task<string> BlockAsync(IEnumerable<string> domains);

    /// <summary>Removes the ZenMode section and flushes DNS. Safe to call when nothing is blocked.</summary>
    Task UnblockAllAsync();

    /// <summary>Domains currently blocked by ZenMode (parsed from the live hosts file).</summary>
    Task<List<string>> GetActiveBlocksAsync();
}
