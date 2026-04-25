using CodeShare.Interfaces;
using CodeShare.Models.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace CodeShare.Controllers;

[ApiController]
[Route("api")]
public class CodeShareController : ControllerBase
{
    private readonly ILogger<CodeShareController> _logger;
    private readonly ISettingsService _settings;
    private readonly IFileService _fileService;
    private readonly IPeerService _peerService;
    private const string RootName = "CodeShare";

    public CodeShareController(
        ILogger<CodeShareController> logger, 
        ISettingsService settings, 
        IFileService fileService, 
        IPeerService peerService)
    {
        _logger = logger;
        _settings = settings;
        _fileService = fileService;
        _peerService = peerService;
    }

    [HttpPost("username")]
    public IActionResult SetUsername([FromBody] UsernameUpdate update)
    {
        if (string.IsNullOrWhiteSpace(update.Username))
        {
            return BadRequest(new { message = "Username cannot be empty." });
        }

        _settings.DeveloperName = update.Username;
        return Ok(new { message = "Username updated successfully.", current_username = _settings.DeveloperName });
    }

    [HttpGet("username")]
    public IActionResult GetUsername()
    {
        return Ok(new { username = _settings.DeveloperName });
    }

    [HttpGet("teammates")]
    public async Task<IActionResult> GetTeammates()
    {
        var teammates = await _peerService.DiscoverTeammatesAsync();
        return Ok(teammates);
    }

    [HttpGet("health")]
    public IActionResult Health()
    {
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

        _logger.LogInformation("Default Upload requested from {Sender} ({IP}).", senderName, remoteIp);

        if (request.File is null || request.File.Length == 0)
        {
            return BadRequest(new { status = "error", message = "A non-empty file is required." });
        }

        var relativeFolder = _fileService.NormalizeRelativePath(request.Path);
        if (relativeFolder is null)
        {
            return BadRequest(new { status = "error", message = "Invalid relative path." });
        }

        var root = _fileService.GetDefaultRoot();
        var targetFolder = _fileService.GetFullPath(root, relativeFolder);
        
        var fullFilePath = await _fileService.SaveFileAsync(targetFolder, request.File);
        
        var apiPath = "/" + Path.GetRelativePath(root, fullFilePath).Replace('\\', '/');
        
        return Ok(new { status = "success", saved_path = apiPath });
    }

    [HttpGet("exists")]
    public IActionResult Exists([FromQuery] string? path)
    {
        var relativePath = _fileService.NormalizeRelativePath(path);
        if (relativePath is null || (string.IsNullOrWhiteSpace(relativePath) && path != null && path != ""))
        {
            return BadRequest(new { message = "Invalid relative path." });
        }

        var fullPath = _fileService.GetFullPath(_fileService.GetDefaultRoot(), relativePath);
        var exists = _fileService.PathExists(fullPath, out bool isDirectory);

        return Ok(new { exists, is_directory = isDirectory });
    }

    [HttpGet("tree")]
    public IActionResult Tree([FromQuery] string? path)
    {
        var relativePath = _fileService.NormalizeRelativePath(path);
        if (relativePath is null)
        {
            return BadRequest(new { message = "Invalid relative path." });
        }

        var root = _fileService.GetDefaultRoot();
        var fullPath = _fileService.GetFullPath(root, relativePath);
        
        if (!Directory.Exists(fullPath))
        {
            return NotFound(new { message = "Directory not found." });
        }

        var node = _fileService.BuildTree(fullPath, relativePath, RootName, "/");
        return Ok(node);
    }
}
