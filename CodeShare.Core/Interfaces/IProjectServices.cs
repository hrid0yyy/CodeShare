using CodeShare.Models;
using CodeShare.Models.DTOs;
using System.Text.Json.Serialization;

namespace CodeShare.Interfaces;

public interface ISettingsService
{
    string DeveloperName { get; set; }
    event EventHandler<string>? OnNameChanged;
}

public interface ISharingService
{
    Task InitializeAsync(string? settingsRoot = null);
    bool AddShare(string alias, string localPath, List<string> allowedIps, bool allowUpload = false, bool allowDownload = false);
    bool RemoveShare(string alias);
    List<ShareEntry> GetShares();
    List<ShareEntry> GetSharesForIp(string remoteIp);
    ShareEntry? GetShareForIp(string alias, string remoteIp);
}

public interface IFileService
{
    string GetDefaultRoot();
    string? NormalizeRelativePath(string? path);
    Task<string> SaveFileAsync(string targetDirectory, IFormFile file);
    TreeNode BuildTree(string directoryPath, string relativePath, string rootName, string apiPathPrefix = "/");
    bool PathExists(string path, out bool isDirectory);
    string GetFullPath(string root, string relativePath);
}

public interface IDiscoveryService : IHostedService
{
}

public interface IPeerService
{
    Task<List<TeammateDto>> DiscoverTeammatesAsync();
    Task<string?> ResolveTeammateIpAsync(string teammateName);
    Task<List<string>> ResolveTargetsAsync(IEnumerable<string> targets);
    Task<string> SendFileAsync(string localFilePath, string teammateName, string shareAlias = "default", string remoteSubPath = "");
    Task<List<ShareDiscoveryDto>> ListTeammateSharesAsync(string teammateName);
    Task<TreeNode?> GetTeammateShareTreeAsync(string teammateName, string shareAlias);
    Task<string> DownloadFileAsync(string teammateName, string shareAlias, string remoteSubPath, string localDestinationDirectory);
    Task<string> GetFileContentAsync(string teammateName, string shareAlias, string remoteSubPath);
    Task<(string? Content, string? Error)> TryGetFileContentAsync(string teammateName, string shareAlias, string remoteSubPath, long maxBytes = 512_000);
}
