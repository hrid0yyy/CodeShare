using System.Net.Http.Headers;
using System.Text.Json;
using CodeShare.Interfaces;
using CodeShare.Models.DTOs;
using Zeroconf;

namespace CodeShare.Services;

public class PeerService : IPeerService
{
    private static readonly HttpClient HttpClient = new();
    private readonly ISettingsService _settings;
    private readonly ILogger<PeerService> _logger;

    public PeerService(ISettingsService settings, ILogger<PeerService> logger)
    {
        _settings = settings;
        _logger = logger;
    }

    public async Task<List<TeammateDto>> DiscoverTeammatesAsync()
    {
        _logger.LogInformation("Scanning local network for teammates...");
        IReadOnlyList<IZeroconfHost> results = await ZeroconfResolver.ResolveAsync("_codeshare._tcp.local.");
        var teammates = new List<TeammateDto>();

        foreach (var host in results)
        {
            foreach (var service in host.Services.Values)
            {
                if (service.Properties != null)
                {
                    foreach (var propertySet in service.Properties)
                    {
                        if (propertySet.TryGetValue("user", out string? broadcastedName))
                        {
                            teammates.Add(new TeammateDto(broadcastedName, host.IPAddress));
                        }
                    }
                }
            }
        }

        return teammates.DistinctBy(t => t.Name).ToList();
    }

    public async Task<string?> ResolveTeammateIpAsync(string teammateName)
    {
        var teammates = await DiscoverTeammatesAsync();
        return teammates.FirstOrDefault(t => t.Name.Equals(teammateName, StringComparison.OrdinalIgnoreCase))?.Ip;
    }

    public async Task<string> SendFileAsync(string localFilePath, string teammateName, string shareAlias = "default", string remoteSubPath = "")
    {
        if (!File.Exists(localFilePath))
        {
            return $"Error: Local file '{localFilePath}' does not exist.";
        }

        var ip = await ResolveTeammateIpAsync(teammateName);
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
            _logger.LogError(ex, "Failed to send file to {Teammate}", teammateName);
            return $"Error: {ex.Message}";
        }
    }

    public async Task<string> ListTeammateSharesAsync(string teammateName)
    {
        var ip = await ResolveTeammateIpAsync(teammateName);
        if (ip == null) return $"Error: Could not find teammate '{teammateName}'.";

        try
        {
            var response = await HttpClient.GetAsync($"http://{ip}:8000/api/shares/discover");
            if (!response.IsSuccessStatusCode) return $"Error: Teammate returned {response.StatusCode}";

            var json = await response.Content.ReadAsStringAsync();
            var shares = JsonSerializer.Deserialize<List<ShareDiscoveryDto>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            
            if (shares == null || shares.Count == 0) return $"{teammateName} has not shared any folders with you.";

            var lines = shares.Select(s => $"- {s.Alias}");
            return $"Folders shared by {teammateName} with you:\n" + string.Join("\n", lines);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    public async Task<string> ListTeammateFilesAsync(string teammateName, string shareAlias, string remoteSubPath = "")
    {
        var ip = await ResolveTeammateIpAsync(teammateName);
        if (ip == null) return $"Error: Could not find teammate '{teammateName}'.";

        try
        {
            var url = $"http://{ip}:8000/api/shares/tree/{shareAlias}?path={Uri.EscapeDataString(remoteSubPath)}";
            var response = await HttpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode) return $"Error: Access denied or folder not found on {teammateName}.";

            var json = await response.Content.ReadAsStringAsync();
            var tree = JsonSerializer.Deserialize<TreeNode>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            
            if (tree == null) return "Error: Could not parse file list.";

            var items = tree.Children?.Select(c => c.Name + (c.IsDirectory ? "/" : "")) ?? Enumerable.Empty<string>();
            return $"Files in {teammateName}/{shareAlias}/{remoteSubPath}:\n" + string.Join("\n", items);
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    public async Task<string> DownloadFileAsync(string teammateName, string shareAlias, string remoteSubPath, string localDestinationDirectory)
    {
        var ip = await ResolveTeammateIpAsync(teammateName);
        if (ip == null) return $"Error: Could not find teammate '{teammateName}'.";

        try
        {
            var url = $"http://{ip}:8000/api/shares/download/{shareAlias}?path={Uri.EscapeDataString(remoteSubPath)}";
            
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("X-Sender-Name", _settings.DeveloperName);

            var response = await HttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode) return $"Error: Download failed. Status: {response.StatusCode}";

            var fileName = Path.GetFileName(remoteSubPath);
            if (string.IsNullOrEmpty(fileName))
            {
                // Try to get from content-disposition header if path didn't have a filename
                fileName = response.Content.Headers.ContentDisposition?.FileName?.Trim('\"') ?? "downloaded_file";
            }

            Directory.CreateDirectory(localDestinationDirectory);
            var localFilePath = Path.Combine(localDestinationDirectory, fileName);

            using var stream = await response.Content.ReadAsStreamAsync();
            using var fileStream = File.Create(localFilePath);
            await stream.CopyToAsync(fileStream);

            return $"Successfully downloaded '{fileName}' from {teammateName}/{shareAlias} to '{localFilePath}'.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to download file from {Teammate}", teammateName);
            return $"Error: {ex.Message}";
        }
    }

    private class ShareDiscoveryDto
    {
        public string Alias { get; set; } = "";
    }
}
