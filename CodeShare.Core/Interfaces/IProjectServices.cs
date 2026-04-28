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

public record ShareDiscoveryDto(
    [property: JsonPropertyName("alias")] string Alias, 
    [property: JsonPropertyName("allow_upload")] bool AllowUpload, 
    [property: JsonPropertyName("allow_download")] bool AllowDownload);

public interface IPeerService
{
    Task<List<TeammateDto>> DiscoverTeammatesAsync();
    Task<string?> ResolveTeammateIpAsync(string teammateName);
    Task<string> SendFileAsync(string localFilePath, string teammateName, string shareAlias = "default", string remoteSubPath = "");
    Task<List<ShareDiscoveryDto>> ListTeammateSharesAsync(string teammateName);
    Task<TreeNode?> GetTeammateShareTreeAsync(string teammateName, string shareAlias);
    Task<string> DownloadFileAsync(string teammateName, string shareAlias, string remoteSubPath, string localDestinationDirectory);
}
