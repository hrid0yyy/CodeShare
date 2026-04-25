using System.ComponentModel;
using ModelContextProtocol.Server;
using Zeroconf;
using System.Net.Http.Headers;

namespace CodeShare;

[McpServerToolType]
public class McpTools
{
    private static readonly HttpClient HttpClient = new();
    private readonly SettingsService _settings;
    private readonly SharingService _sharing;

    public McpTools(SettingsService settings, SharingService sharing)
    {
        _settings = settings;
        _sharing = sharing;
    }

    [McpServerTool, Description("Creates a virtual share for specific teammates based on their current IP address.")]
    public async Task<string> CreateShare(
        [Description("Absolute local path of the folder to share.")] string localPath,
        [Description("Virtual name for the share (e.g. 'project-x').")] string alias,
        [Description("Comma-separated list of teammate usernames or IPs allowed to access (use '*' for everyone).")] string allowedTargets)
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

            // Try to resolve username to IP
            var resolvedIp = await FindTeammateIpAsync(target);
            if (resolvedIp != null)
            {
                allowedIps.Add(resolvedIp);
            }
            else
            {
                // Assume it's an IP already if we can't find a teammate with that name
                allowedIps.Add(target);
            }
        }

        if (_sharing.AddShare(alias, localPath, allowedIps))
        {
            return $"Successfully shared '{localPath}' as '{alias}' for IPs: {string.Join(", ", allowedIps)}";
        }
        return "Error: Could not create share. Verify the local path exists.";
    }

    [McpServerTool, Description("Lists all folders you are currently sharing.")]
    public string ListShares()
    {
        var shares = _sharing.GetShares();
        if (shares.Count == 0) return "You have no active shares.";

        var lines = shares.Select(s => $"- {s.Alias} -> {s.LocalPath} (Allowed IPs: {string.Join(", ", s.AllowedIps)})");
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
        if (!File.Exists(localFilePath))
        {
            return $"Error: Local file '{localFilePath}' does not exist.";
        }

        var ip = await FindTeammateIpAsync(teammateName);
        if (ip == null)
        {
            return $"Error: Could not find teammate '{teammateName}' on the local network.";
        }

        try
        {
            using var form = new MultipartFormDataContent();
            using var fileStream = File.OpenRead(localFilePath);
            using var streamContent = new StreamContent(fileStream);
            streamContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");

            form.Add(streamContent, "file", Path.GetFileName(localFilePath));
            form.Add(new StringContent(remoteSubPath), "path");

            var url = shareAlias.Equals("default", StringComparison.OrdinalIgnoreCase) 
                ? $"http://{ip}:8000/api/upload" 
                : $"http://{ip}:8000/api/shares/upload/{shareAlias}";

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = form;
            request.Headers.Add("X-Sender-Name", _settings.DeveloperName);

            var response = await HttpClient.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadAsStringAsync();
                return $"Successfully sent to {teammateName}/{shareAlias}. Response: {result}";
            }

            return $"Error: Failed to upload. Status: {response.StatusCode}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    private string GetRoot()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CodeShare");
        if (!Directory.Exists(root)) Directory.CreateDirectory(root);
        return root;
    }

    [McpServerTool, Description("Checks if a file exists in your local dropzone.")]
    public string CheckLocalExists([Description("Relative path to check.")] string path)
    {
        var root = GetRoot();
        var fullPath = Path.Combine(root, path.TrimStart('/', '\\'));
        if (Directory.Exists(fullPath)) return $"Path '{path}' exists and is a directory.";
        if (File.Exists(fullPath)) return $"Path '{path}' exists and is a file.";
        return $"Path '{path}' does not exist.";
    }

    [McpServerTool, Description("Lists files in your local dropzone.")]
    public string ListLocalFiles([Description("Relative path to list.")] string path = "")
    {
        var root = GetRoot();
        var fullPath = Path.Combine(root, path.TrimStart('/', '\\'));
        if (!Directory.Exists(fullPath)) return $"Error: Directory '{path}' does not exist.";
        var items = Directory.GetFileSystemEntries(fullPath).Select(p => Path.GetFileName(p) + (Directory.Exists(p) ? "/" : ""));
        return string.Join("\n", items);
    }

    [McpServerTool, Description("Lists all teammates currently available on the local network (includes usernames and IPs).")]
    public async Task<string> ListTeammates()
    {
        IReadOnlyList<IZeroconfHost> results = await ZeroconfResolver.ResolveAsync("_codeshare._tcp.local.");
        var teammates = new List<string>();

        foreach (var host in results)
        {
            var userProperty = host.Services.Values
                .SelectMany(s => s.Properties)
                .FirstOrDefault(p => p.ContainsKey("user"));

            if (userProperty != null)
            {
                teammates.Add($"{userProperty["user"]} (IP: {host.IPAddress})");
            }
        }

        if (teammates.Count == 0) return "No teammates found.";
        return "Available teammates:\n- " + string.Join("\n- ", teammates.Distinct());
    }

    private static async Task<string?> FindTeammateIpAsync(string targetName)
    {
        IReadOnlyList<IZeroconfHost> results = await ZeroconfResolver.ResolveAsync("_codeshare._tcp.local.");
        foreach (var host in results)
        {
            foreach (var service in host.Services.Values)
            {
                foreach (var propertySet in service.Properties)
                {
                    if (propertySet.TryGetValue("user", out string? broadcastedName) && 
                        broadcastedName.Equals(targetName, StringComparison.OrdinalIgnoreCase))
                    {
                        return host.IPAddress;
                    }
                }
            }
        }
        return null;
    }
}

