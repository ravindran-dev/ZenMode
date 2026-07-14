using System.Text;
using ZenMode.Helpers;
using ZenMode.Services.Interfaces;

namespace ZenMode.Services;

public sealed class HostsFileService : IHostsFileService
{
    private const string BeginMarker = "# === ZenMode BLOCK BEGIN (managed, do not edit) ===";
    private const string EndMarker = "# === ZenMode BLOCK END ===";

    private static readonly string HostsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");

    private readonly ILogService _log;
    private readonly string _backupDir;

    public HostsFileService(ILogService log)
    {
        _log = log;
        _backupDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ZenMode", "hosts-backups");
        Directory.CreateDirectory(_backupDir);
    }

    public bool CanModifyHostsFile
    {
        get
        {
            try
            {
                using var fs = new FileStream(HostsPath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
                return true;
            }
            catch { return false; }
        }
    }

    public async Task<string> BlockAsync(IEnumerable<string> domains)
    {
        string original = await File.ReadAllTextAsync(HostsPath);

        string backupPath = Path.Combine(_backupDir, $"hosts-{DateTime.Now:yyyyMMdd-HHmmss}.bak");
        await File.WriteAllTextAsync(backupPath, original);

        var sb = new StringBuilder(StripFocusSection(original).TrimEnd());
        sb.AppendLine();
        sb.AppendLine();
        sb.AppendLine(BeginMarker);
        int count = 0;
        foreach (var raw in domains.Select(Normalize).Where(d => d.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            sb.AppendLine($"0.0.0.0 {raw}");
            sb.AppendLine($"0.0.0.0 www.{raw}");
            count++;
        }
        sb.AppendLine(EndMarker);

        await WriteHostsAsync(sb.ToString());
        FlushDns();
        _log.Info($"Blocked {count} domains via hosts file. Backup: {backupPath}");
        return backupPath;
    }

    public async Task UnblockAllAsync()
    {
        string current = await File.ReadAllTextAsync(HostsPath);
        string cleaned = StripFocusSection(current);
        if (cleaned == current) return; // nothing of ours in the file

        await WriteHostsAsync(cleaned.TrimEnd() + Environment.NewLine);
        FlushDns();
        _log.Info("Removed ZenMode block section from hosts file.");
    }

    public async Task<List<string>> GetActiveBlocksAsync()
    {
        var blocked = new List<string>();
        if (!File.Exists(HostsPath)) return blocked;

        bool inside = false;
        foreach (var line in await File.ReadAllLinesAsync(HostsPath))
        {
            if (line.Contains(BeginMarker)) { inside = true; continue; }
            if (line.Contains(EndMarker)) break;
            if (!inside) continue;

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && !parts[1].StartsWith("www.", StringComparison.OrdinalIgnoreCase))
                blocked.Add(parts[1]);
        }
        return blocked;
    }

    private static string StripFocusSection(string content)
    {
        int begin = content.IndexOf(BeginMarker, StringComparison.Ordinal);
        if (begin < 0) return content;
        int end = content.IndexOf(EndMarker, begin, StringComparison.Ordinal);
        if (end < 0) return content[..begin]; // truncated section (crash mid-write) — drop it all
        return content[..begin] + content[(end + EndMarker.Length)..];
    }

    private static async Task WriteHostsAsync(string content)
    {
        // Write-then-replace is not possible for the hosts file across volumes;
        // a direct write is standard practice here and we always hold a backup.
        // UTF-8 without BOM: the DNS resolver rejects a BOM at the top of the file.
        await File.WriteAllTextAsync(HostsPath, content, new UTF8Encoding(false));
    }

    private static string Normalize(string domain)
    {
        string d = domain.Trim().ToLowerInvariant();
        d = d.Replace("https://", "").Replace("http://", "");
        if (d.StartsWith("www.")) d = d[4..];
        return d.TrimEnd('/');
    }

    private void FlushDns()
    {
        try { NativeMethods.DnsFlushResolverCache(); }
        catch (Exception ex) { _log.Warn($"DNS flush failed: {ex.Message}"); }
    }
}
