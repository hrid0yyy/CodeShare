using System.Collections.Concurrent;
using System.Text.Json;
using CodeShare.Interfaces;
using CodeShare.Models;

namespace CodeShare.Services;

public class SharingService : ISharingService
{
    private readonly ConcurrentDictionary<string, ShareEntry> _shares = new(StringComparer.OrdinalIgnoreCase);
    private readonly ILogger<SharingService> _logger;
    private string? _settingsPath;
    private string? _defaultPath;

    public SharingService(ILogger<SharingService> logger)
    {
        _logger = logger;
    }

    public async Task InitializeAsync(string? settingsRoot = null)
    {
        _defaultPath = settingsRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CodeShare");
        var settingsDir = Path.Combine(_defaultPath, "settings");
        Directory.CreateDirectory(settingsDir);
        _settingsPath = Path.Combine(settingsDir, "shares.json");

        InitializeDefaultShare();
        await LoadSharesAsync();
    }

    private void InitializeDefaultShare()
    {
        if (_defaultPath == null) return;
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

    private async Task LoadSharesAsync()
    {
        if (_settingsPath == null || !File.Exists(_settingsPath)) return;

        try
        {
            var json = await File.ReadAllTextAsync(_settingsPath);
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
                    else
                    {
                        _logger.LogWarning("Share {Alias} path {Path} does not exist. Keeping entry but it may be inaccessible.", share.Alias, share.LocalPath);
                        // Keeping it for now as per code review #22 (don't silently drop)
                        _shares[share.Alias] = share;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading shares from {Path}", _settingsPath);
        }
    }

    private async Task SaveSharesAsync()
    {
        if (_settingsPath == null) return;
        try
        {
            var toSave = _shares.Values
                .Where(s => !s.Alias.Equals("default", StringComparison.OrdinalIgnoreCase))
                .ToList();
            
            var json = JsonSerializer.Serialize(toSave, new JsonSerializerOptions { WriteIndented = true });
            // Using WriteAllTextAsync is generally fine, but let's be explicit if needed.
            // Actually, WriteAllTextAsync handles closing the stream. 
            // The issue might be a race between SaveSharesAsync (fire-and-forget) and Dispose.
            await File.WriteAllTextAsync(_settingsPath, json);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving shares to {Path}", _settingsPath);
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
        _ = SaveSharesAsync();
        return true;
    }

    public bool RemoveShare(string alias)
    {
        if (alias.Equals("default", StringComparison.OrdinalIgnoreCase)) return false;
        
        if (_shares.TryRemove(alias, out _))
        {
            _ = SaveSharesAsync();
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
        // Normalize IPv4-mapped IPv6 addresses
        if (remoteIp.StartsWith("::ffff:")) remoteIp = remoteIp[7..];

        return share.AllowedIps.Contains("*") || 
               share.AllowedIps.Contains(remoteIp);
        // Removed unconditional localhost bypass (Security Issue #2)
    }
}
