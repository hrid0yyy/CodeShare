using System.Collections.Concurrent;
using System.Text.Json;
using CodeShare.Interfaces;
using CodeShare.Models;

namespace CodeShare.Services;

public class SharingService : ISharingService
{
    private readonly ConcurrentDictionary<string, ShareEntry> _shares = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _settingsPath;
    private readonly string _defaultPath;

    public SharingService()
    {
        _defaultPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CodeShare");
        var settingsDir = Path.Combine(_defaultPath, "settings");
        Directory.CreateDirectory(settingsDir);
        _settingsPath = Path.Combine(settingsDir, "shares.json");

        InitializeDefaultShare();
        LoadShares();
    }

    private void InitializeDefaultShare()
    {
        Directory.CreateDirectory(_defaultPath);
        _shares["default"] = new ShareEntry
        {
            Alias = "default",
            LocalPath = _defaultPath,
            AllowedIps = new List<string> { "*" },
            AllowUpload = true,
            AllowDownload = true
        };
    }

    private void LoadShares()
    {
        if (!File.Exists(_settingsPath)) return;

        try
        {
            var json = File.ReadAllText(_settingsPath);
            var savedShares = JsonSerializer.Deserialize<List<ShareEntry>>(json);
            if (savedShares != null)
            {
                foreach (var share in savedShares)
                {
                    if (share.Alias.Equals("default", StringComparison.OrdinalIgnoreCase)) continue;
                    
                    if (Directory.Exists(share.LocalPath))
                    {
                        _shares[share.Alias] = share;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // Log error or handle silently as it's a background load
            Console.WriteLine($"Error loading shares: {ex.Message}");
        }
    }

    private void SaveShares()
    {
        try
        {
            // We only save non-default shares as the default is recreated on startup
            var toSave = _shares.Values
                .Where(s => !s.Alias.Equals("default", StringComparison.OrdinalIgnoreCase))
                .ToList();
            
            var json = JsonSerializer.Serialize(toSave, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_settingsPath, json);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error saving shares: {ex.Message}");
        }
    }

    public bool AddShare(string alias, string localPath, List<string> allowedIps, bool allowUpload = false, bool allowDownload = false)
    {
        if (string.IsNullOrWhiteSpace(alias) || !Directory.Exists(localPath))
            return false;

        var entry = new ShareEntry
        {
            Alias = alias.Trim().ToLowerInvariant(),
            LocalPath = localPath,
            AllowedIps = allowedIps.Select(ip => ip.Trim()).ToList(),
            AllowUpload = allowUpload,
            AllowDownload = allowDownload
        };

        _shares[entry.Alias] = entry;
        SaveShares();
        return true;
    }

    public bool RemoveShare(string alias)
    {
        if (alias.Equals("default", StringComparison.OrdinalIgnoreCase)) return false;
        
        if (_shares.TryRemove(alias, out _))
        {
            SaveShares();
            return true;
        }
        return false;
    }

    public List<ShareEntry> GetShares() => _shares.Values.ToList();

    public List<ShareEntry> GetSharesForIp(string remoteIp)
    {
        return _shares.Values
            .Where(s => IsIpAllowed(s, remoteIp))
            .ToList();
    }

    public ShareEntry? GetShareForIp(string alias, string remoteIp)
    {
        if (!_shares.TryGetValue(alias, out var share))
            return null;

        return IsIpAllowed(share, remoteIp) ? share : null;
    }

    private bool IsIpAllowed(ShareEntry share, string remoteIp)
    {
        if (remoteIp.StartsWith("::ffff:")) remoteIp = remoteIp.Replace("::ffff:", "");

        return share.AllowedIps.Contains("*") || 
               share.AllowedIps.Contains(remoteIp) || 
               remoteIp == "127.0.0.1" || 
               remoteIp == "::1" || 
               remoteIp == "localhost";
    }
}
