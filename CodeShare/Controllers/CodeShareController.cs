using Microsoft.AspNetCore.Mvc;
using Zeroconf;

namespace CodeShare.Controllers;

[ApiController]
[Route("api")]
public class CodeShareController : ControllerBase
{
    private readonly string _codeShareControllerRoot;
    private readonly ILogger<CodeShareController> _logger;
    private const string RootName = "CodeShare";

    private readonly SettingsService _settings;

    public CodeShareController(IWebHostEnvironment environment, ILogger<CodeShareController> logger, SettingsService settings)
    {
        _logger = logger;
        _settings = settings;
        _codeShareControllerRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CodeShare");
        Directory.CreateDirectory(_codeShareControllerRoot);
        _logger.LogInformation("CodeShareController initialized. Root path: {RootPath}", _codeShareControllerRoot);
    }

    [HttpPost("username")]
    public IActionResult SetUsername([FromBody] UsernameUpdate update)
    {
        _logger.LogInformation("Username change requested. Old: {Old}, New: {New}", _settings.DeveloperName, update.Username);
        if (string.IsNullOrWhiteSpace(update.Username))
        {
            _logger.LogWarning("Username change failed: Empty username.");
            return BadRequest(new { message = "Username cannot be empty." });
        }

        _settings.DeveloperName = update.Username;
        return Ok(new { message = "Username updated successfully.", current_username = _settings.DeveloperName });
    }

    [HttpGet("username")]
    public IActionResult GetUsername()
    {
        _logger.LogDebug("Current username requested: {Username}", _settings.DeveloperName);
        return Ok(new { username = _settings.DeveloperName });
    }

    public class UsernameUpdate
    {
        public string? Username { get; set; }
    }

    [HttpGet("teammates")]
    public async Task<IActionResult> GetTeammates()
    {
        _logger.LogInformation("Discovery requested: Scanning local network for teammates.");
        IReadOnlyList<IZeroconfHost> results = await ZeroconfResolver.ResolveAsync("_codeshare._tcp.local.");
        var teammates = new List<object>();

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
                            teammates.Add(new { name = broadcastedName, ip = host.IPAddress });
                        }
                    }
                }
            }
        }

        var distinctTeammates = teammates.DistinctBy(t => t.ToString()).ToList();
        _logger.LogInformation("Discovery complete. Found {Count} teammates.", distinctTeammates.Count);
        return Ok(distinctTeammates);
    }

    [HttpGet("health")]
    public IActionResult Health()
    {
        _logger.LogDebug("Health check requested.");
        return Ok(new
        {
            status = "healthy",
            timestamp_utc = DateTime.UtcNow
        });
    }

    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(long.MaxValue)]
    public async Task<IActionResult> Upload([FromForm] UploadRequest request)
    {
        var senderName = Request.Headers["X-Sender-Name"].ToString() ?? "Unknown";
        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        _logger.LogInformation("Default Upload requested from {Sender} ({IP}). Target Sub-path: {Path}", 
            senderName, remoteIp, request.Path);

        var file = request.File;
        if (file is null || file.Length == 0)
        {
            _logger.LogWarning("Upload failed: File is empty or null.");
            return BadRequest(new { status = "error", message = "A non-empty file is required." });
        }

        var relativeFolder = NormalizeRelativePath(request.Path);
        if (relativeFolder is null)
        {
            _logger.LogWarning("Upload failed: Invalid relative path {Path}", request.Path);
            return BadRequest(new { status = "error", message = "Invalid relative path." });
        }

        var targetFolder = Path.Combine(_codeShareControllerRoot, relativeFolder);
        Directory.CreateDirectory(targetFolder);

        var fileName = Path.GetFileName(file.FileName);
        var fullFilePath = Path.Combine(targetFolder, fileName);

        _logger.LogInformation("Saving file to {FullFilePath}", fullFilePath);
        await using (var stream = System.IO.File.Create(fullFilePath))
        {
            await file.CopyToAsync(stream);
        }

        var savedPath = BuildApiPath(Path.Combine(relativeFolder, fileName));
        _logger.LogInformation("File saved successfully: {SavedPath}", savedPath);
        return Ok(new { status = "success", saved_path = savedPath });
    }

    [HttpGet("exists")]
    public IActionResult Exists([FromQuery] string? path)
    {
        _logger.LogInformation("Exists check requested for path: {Path}", path);
        var relativePath = NormalizeRelativePath(path);
        if (relativePath is null || string.IsNullOrWhiteSpace(relativePath))
        {
            _logger.LogWarning("Exists check failed: Invalid or missing path.");
            return BadRequest(new { message = "Query parameter 'path' is required and must be a valid relative path." });
        }

        var fullPath = Path.Combine(_codeShareControllerRoot, relativePath);
        var isDirectory = Directory.Exists(fullPath);
        var isFile = System.IO.File.Exists(fullPath);

        _logger.LogInformation("Path search result - Exists: {Exists}, IsDirectory: {IsDirectory}", isDirectory || isFile, isDirectory);
        return Ok(new
        {
            exists = isDirectory || isFile,
            is_directory = isDirectory
        });
    }

    [HttpGet("tree")]
    public IActionResult Tree([FromQuery] string? path)
    {
        _logger.LogInformation("Tree requested for path: {Path}", path);
        var relativePath = NormalizeRelativePath(path);
        if (relativePath is null)
        {
            _logger.LogWarning("Tree failed: Invalid relative path.");
            return BadRequest(new { message = "Invalid relative path." });
        }

        var fullPath = Path.Combine(_codeShareControllerRoot, relativePath);
        if (!Directory.Exists(fullPath))
        {
            _logger.LogWarning("Tree failed: Directory not found at {FullPath}", fullPath);
            return NotFound(new { message = "Directory not found." });
        }

        var node = BuildTree(fullPath, relativePath);
        _logger.LogInformation("Tree generated successfully for {Path}", path);
        return Ok(node);
    }

    private TreeNode BuildTree(string directoryPath, string relativePath)
    {
        var directoryInfo = new DirectoryInfo(directoryPath);
        var children = new List<TreeNode>();

        foreach (var directory in directoryInfo.GetDirectories().OrderBy(d => d.Name))
        {
            var childRelativePath = CombineRelativePath(relativePath, directory.Name);
            children.Add(BuildTree(directory.FullName, childRelativePath));
        }

        foreach (var file in directoryInfo.GetFiles().OrderBy(f => f.Name))
        {
            var childRelativePath = CombineRelativePath(relativePath, file.Name);
            children.Add(new TreeNode(file.Name, BuildApiPath(childRelativePath), false, null));
        }

        var nodeName = string.IsNullOrEmpty(relativePath) ? RootName : directoryInfo.Name;
        var nodePath = string.IsNullOrEmpty(relativePath) ? "/" : BuildApiPath(relativePath);

        return new TreeNode(nodeName, nodePath, true, children);
    }

    private static string CombineRelativePath(string left, string right)
    {
        if (string.IsNullOrEmpty(left))
        {
            return right;
        }

        return Path.Combine(left, right);
    }

    private static string? NormalizeRelativePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        var normalized = path.Trim().Replace('\\', '/').Trim('/');
        if (string.IsNullOrEmpty(normalized))
        {
            return string.Empty;
        }

        if (normalized.StartsWith('/') || Path.IsPathRooted(normalized))
        {
            return null;
        }

        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(segment => segment == "." || segment == ".."))
        {
            return null;
        }

        return Path.Combine(segments);
    }

    private static string BuildApiPath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return "/";
        }

        return "/" + relativePath.Replace('\\', '/').Trim('/');
    }

    public sealed class UploadRequest
    {
        public IFormFile? File { get; set; }

        public string? Path { get; set; }
    }

    private sealed record TreeNode(string name, string path, bool is_directory, List<TreeNode>? children);
}
