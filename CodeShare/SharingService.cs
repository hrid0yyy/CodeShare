using System.Collections.Concurrent;

namespace CodeShare;

public class ShareEntry
{
    public required string Alias { get; set; }
    public required string LocalPath { get; set; }
    public List<string> AllowedIps { get; set; } = new();
}

public class SharingService
{
    private readonly ConcurrentDictionary<string, ShareEntry> _shares = new(StringComparer.OrdinalIgnoreCase);

    public SharingService()
    {
        var defaultPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CodeShare");
        Directory.CreateDirectory(defaultPath);
        
        _shares["default"] = new ShareEntry
        {
            Alias = "default",
            LocalPath = defaultPath,
            AllowedIps = new List<string> { "*" } // Everyone on the network can access the default dropzone
        };
    }

    public bool AddShare(string alias, string localPath, List<string> allowedIps)
    {
        if (string.IsNullOrWhiteSpace(alias) || !Directory.Exists(localPath))
            return false;

        var entry = new ShareEntry
        {
            Alias = alias.Trim().ToLowerInvariant(),
            LocalPath = localPath,
            AllowedIps = allowedIps.Select(ip => ip.Trim()).ToList()
        };

        _shares[entry.Alias] = entry;
        return true;
    }

    public bool RemoveShare(string alias)
    {
        if (alias.Equals("default", StringComparison.OrdinalIgnoreCase)) return false;
        return _shares.TryRemove(alias, out _);
    }

    public List<ShareEntry> GetShares() => _shares.Values.ToList();

    public ShareEntry? GetShareForIp(string alias, string remoteIp)
    {
        if (!_shares.TryGetValue(alias, out var share))
            return null;

        // Clean IPv6-mapped IPv4 addresses (like ::ffff:192.168.1.1)
        if (remoteIp.StartsWith("::ffff:")) remoteIp = remoteIp.Replace("::ffff:", "");

        if (share.AllowedIps.Contains("*") || share.AllowedIps.Contains(remoteIp) || remoteIp == "127.0.0.1" || remoteIp == "::1")
        {
            return share;
        }

        return null;
    }
}
