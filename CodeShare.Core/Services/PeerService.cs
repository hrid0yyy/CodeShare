using System.Net.Http.Headers;
using System.Text.Json;
using System.Collections.Concurrent;
using CodeShare.Interfaces;
using CodeShare.Models.DTOs;
using Zeroconf;

namespace CodeShare.Services;

public class PeerService : IPeerService
{
    private static readonly HttpClient HttpClient = new();
    private readonly ISettingsService _settings;
    private readonly ILogger<PeerService> _logger;
    private readonly ConcurrentDictionary<string, (string Ip, DateTime Expiry)> _resolutionCache = new();
    private readonly TimeSpan _cacheDuration = TimeSpan.FromSeconds(30);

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
                            
                            // Update cache while we're at it
                            _resolutionCache[broadcastedName] = (host.IPAddress, DateTime.UtcNow.Add(_cacheDuration));
                        }
                    }
                }
            }
        }

        // Security Issue #17: Deduplicate by IP, as names are user-controlled
        return teammates.DistinctBy(t => t.Ip).ToList();
    }

    public async Task<string?> ResolveTeammateIpAsync(string teammateName)
    {
        if (_resolutionCache.TryGetValue(teammateName, out var cached) && cached.Expiry > DateTime.UtcNow)
        {
            return cached.Ip;
        }

        var teammates = await DiscoverTeammatesAsync();
        var ip = teammates.FirstOrDefault(t => t.Name.Equals(teammateName, StringComparison.OrdinalIgnoreCase))?.Ip;
        
        if (ip != null)
        {
            _resolutionCache[teammateName] = (ip, DateTime.UtcNow.Add(_cacheDuration));
        }
        
        return ip;
    }

    public async Task<List<string>> ResolveTargetsAsync(IEnumerable<string> targets)
    {
        var resolvedIps = new List<string>();
        foreach (var target in targets)
        {
            if (target == "*")
            {
                resolvedIps.Add("*");
                continue;
            }

            // Try to resolve as a username, otherwise treat as IP
            var resolvedIp = await ResolveTeammateIpAsync(target);
            resolvedIps.Add(resolvedIp ?? target);
        }
        return resolvedIps;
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
            var senderName = _settings.DeveloperName;
            senderName = senderName.Length > 50 ? senderName[..50] : senderName;
            request.Headers.Add("X-Sender-Name", senderName);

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

    public async Task<List<ShareDiscoveryDto>> ListTeammateSharesAsync(string teammateName)
    {
        var ip = await ResolveTeammateIpAsync(teammateName);
        if (ip == null) return new List<ShareDiscoveryDto>();

        try
        {
            var response = await HttpClient.GetAsync($"http://{ip}:8000/api/shares/discover");
            if (!response.IsSuccessStatusCode) return new List<ShareDiscoveryDto>();

            var json = await response.Content.ReadAsStringAsync();
            var shares = JsonSerializer.Deserialize<List<ShareDiscoveryDto>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            
            return shares ?? new List<ShareDiscoveryDto>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list shares for {Teammate}", teammateName);
            return new List<ShareDiscoveryDto>();
        }
    }

    public async Task<TreeNode?> GetTeammateShareTreeAsync(string teammateName, string shareAlias)
    {
        var ip = await ResolveTeammateIpAsync(teammateName);
        if (ip == null) return null;

        try
        {
            var response = await HttpClient.GetAsync($"http://{ip}:8000/api/shares/tree/{shareAlias}");
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<TreeNode>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get tree for {Teammate}/{Share}", teammateName, shareAlias);
            return null;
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

    public async Task<string> GetFileContentAsync(string teammateName, string shareAlias, string remoteSubPath)
    {
        var ip = await ResolveTeammateIpAsync(teammateName);
        if (ip == null) return "Error: Teammate not found.";

        try
        {
            var url = $"http://{ip}:8000/api/shares/download/{shareAlias}?path={Uri.EscapeDataString(remoteSubPath)}";

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("X-Sender-Name", _settings.DeveloperName);

            var response = await HttpClient.SendAsync(request);
            if (!response.IsSuccessStatusCode) return $"Error: Failed to fetch content. Status: {response.StatusCode}";

            return await response.Content.ReadAsStringAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get file content from {Teammate}", teammateName);
            return $"Error: {ex.Message}";
        }
    }

    public async Task<(string? Content, string? Error)> TryGetFileContentAsync(string teammateName, string shareAlias, string remoteSubPath, long maxBytes = 512_000)
    {
        var ip = await ResolveTeammateIpAsync(teammateName);
        if (ip == null) return (null, "Teammate not found on the network.");

        try
        {
            var url = $"http://{ip}:8000/api/shares/download/{shareAlias}?path={Uri.EscapeDataString(remoteSubPath)}";

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("X-Sender-Name", _settings.DeveloperName);

            var response = await HttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode)
                return (null, $"Server returned {(int)response.StatusCode} {response.ReasonPhrase}.");

            var contentLength = response.Content.Headers.ContentLength;
            if (contentLength > maxBytes)
                return (null, $"File is too large to preview ({contentLength / 1024} KB). Maximum is {maxBytes / 1024} KB.");

            var content = await response.Content.ReadAsStringAsync();
            return (content, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get file content from {Teammate}", teammateName);
            return (null, ex.Message);
        }
    }
}
