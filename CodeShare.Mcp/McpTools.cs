using System.ComponentModel;
using CodeShare.Interfaces;
using ModelContextProtocol.Server;

namespace CodeShare.Mcp;

[McpServerToolType]
public class McpTools
{
    private readonly ISettingsService _settings;
    private readonly ISharingService _sharing;
    private readonly IFileService _fileService;
    private readonly IPeerService _peerService;

    public McpTools(ISettingsService settings, ISharingService sharing, IFileService fileService, IPeerService peerService)
    {
        _settings = settings;
        _sharing = sharing;
        _fileService = fileService;
        _peerService = peerService;
    }

    [McpServerTool, Description("Creates a virtual share for specific teammates based on their current IP address.")]
    public async Task<string> CreateShare(
        [Description("Absolute local path of the folder to share.")] string localPath,
        [Description("Virtual name for the share (e.g. 'project-x').")] string alias,
        [Description("Comma-separated list of teammate usernames or IPs allowed to access (use '*' for everyone).")] string allowedTargets,
        [Description("Whether teammates are allowed to upload files to this share.")] bool allowUpload = false,
        [Description("Whether teammates are allowed to download files from this share.")] bool allowDownload = false)
    {
        var targets = allowedTargets.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();
        var allowedIps = new List<string>();

        foreach (var target in targets)
        {
            if (target == "*")
            {
                allowedIps.Add("*");
                continue;
            }

            var resolvedIp = await _peerService.ResolveTeammateIpAsync(target);
            allowedIps.Add(resolvedIp ?? target);
        }

        if (_sharing.AddShare(alias, localPath, allowedIps, allowUpload, allowDownload))
        {
            var perms = (allowUpload ? "Upload" : "") + (allowUpload && allowDownload ? "/" : "") + (allowDownload ? "Download" : "");
            return $"Successfully shared '{localPath}' as '{alias}' for IPs: {string.Join(", ", allowedIps)} with permissions: {perms}";
        }
        return "Error: Could not create share. Verify the local path exists.";
    }

    [McpServerTool, Description("Lists all folders you are currently sharing.")]
    public string ListShares()
    {
        var shares = _sharing.GetShares();
        if (shares.Count == 0) return "You have no active shares.";

        var lines = shares.Select(s => 
        {
            var perms = (s.AllowUpload ? "Upload" : "") + (s.AllowUpload && s.AllowDownload ? "/" : "") + (s.AllowDownload ? "Download" : "");
            return $"- {s.Alias} -> {s.LocalPath} (Allowed IPs: {string.Join(", ", s.AllowedIps)}) [Perms: {perms}]";
        });
        return "Active Shares:\n" + string.Join("\n", lines);
    }

    [McpServerTool, Description("Stops sharing a folder.")]
    public string RemoveShare([Description("The alias of the share to remove.")] string alias)
    {
        if (_sharing.RemoveShare(alias)) return $"Successfully removed share '{alias}'.";
        return $"Error: Could not remove share '{alias}' (you cannot remove 'default').";
    }

    [McpServerTool, Description("Updates your developer name that is broadcasted to teammates on the local network.")]
    public string SetUsername([Description("The new username to use.")] string newUsername)
    {
        if (string.IsNullOrWhiteSpace(newUsername))
        {
            return "Error: Username cannot be empty.";
        }
        _settings.DeveloperName = newUsername;
        return $"Successfully updated your username to '{newUsername}'.";
    }

    [McpServerTool, Description("Returns your current developer name.")]
    public string GetUsername() => $"Your current username is '{_settings.DeveloperName}'.";

    [McpServerTool, Description("Sends a local file to a teammate's CodeShare dropzone or a specific shared folder.")]
    public async Task<string> SendFile(
        [Description("The full local path of the file to send.")] string localFilePath,
        [Description("The name of the teammate (e.g., 'refat', 'hridoy').")] string teammateName,
        [Description("The virtual share alias on the teammate's machine (default is 'default').")] string shareAlias = "default",
        [Description("Optional sub-path within that share.")] string remoteSubPath = "")
    {
        return await _peerService.SendFileAsync(localFilePath, teammateName, shareAlias, remoteSubPath);
    }

    [McpServerTool, Description("Checks if a file exists in your local dropzone.")]
    public string CheckLocalExists([Description("Relative path to check.")] string path)
    {
        var root = _fileService.GetDefaultRoot();
        var fullPath = _fileService.GetFullPath(root, path);
        
        if (_fileService.PathExists(fullPath, out bool isDirectory))
        {
            return $"Path '{path}' exists and is a {(isDirectory ? "directory" : "file")}.";
        }
        return $"Path '{path}' does not exist.";
    }

    [McpServerTool, Description("Lists files in your local dropzone.")]
    public string ListLocalFiles([Description("Relative path to list.")] string path = "")
    {
        var root = _fileService.GetDefaultRoot();
        var fullPath = _fileService.GetFullPath(root, path);

        if (!Directory.Exists(fullPath)) return $"Error: Directory '{path}' does not exist.";
        
        var items = Directory.GetFileSystemEntries(fullPath)
            .Select(p => Path.GetFileName(p) + (Directory.Exists(p) ? "/" : ""));
            
        return string.Join("\n", items);
    }

    [McpServerTool, Description("Lists all teammates currently available on the local network (includes usernames and IPs).")]
    public async Task<string> ListTeammates()
    {
        var teammates = await _peerService.DiscoverTeammatesAsync();
        if (teammates.Count == 0) return "No teammates found.";
        
        var lines = teammates.Select(t => $"{t.Name} (IP: {t.Ip})");
        return "Available teammates:\n- " + string.Join("\n- ", lines);
    }

    [McpServerTool, Description("Lists the virtual folder names a teammate has shared specifically with you.")]
    public async Task<string> ListTeammateShares([Description("The name of the teammate.")] string teammateName)
    {
        return await _peerService.ListTeammateSharesAsync(teammateName);
    }

    [McpServerTool, Description("Lists files inside a teammate's shared folder if you have access.")]
    public async Task<string> ListTeammateFiles(
        [Description("The name of the teammate.")] string teammateName,
        [Description("The virtual share alias.")] string shareAlias,
        [Description("Optional sub-path within that share.")] string remoteSubPath = "")
    {
        return await _peerService.ListTeammateFilesAsync(teammateName, shareAlias, remoteSubPath);
    }

    [McpServerTool, Description("Downloads a file from a teammate's shared folder to your local machine.")]
    public async Task<string> DownloadFile(
        [Description("The name of the teammate.")] string teammateName,
        [Description("The virtual share alias.")] string shareAlias,
        [Description("The relative path of the file inside that share.")] string remoteFilePath,
        [Description("The local directory where the file should be saved.")] string localDestinationDirectory)
    {
        return await _peerService.DownloadFileAsync(teammateName, shareAlias, remoteFilePath, localDestinationDirectory);
    }
}
