using CodeShare.Interfaces;
using CodeShare.Models.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace CodeShare.Controllers;

[ApiController]
[Route("api/shares")]
public class SharesController : ControllerBase
{
    private readonly ISharingService _sharingService;
    private readonly IFileService _fileService;
    private readonly ILogger<SharesController> _logger;

    public SharesController(ISharingService sharingService, IFileService fileService, ILogger<SharesController> logger)
    {
        _sharingService = sharingService;
        _fileService = fileService;
        _logger = logger;
    }

    private string GetRemoteIp() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    [HttpGet("discover")]
    public IActionResult DiscoverAccessibleShares()
    {
        var remoteIp = GetRemoteIp();
        var accessibleShares = _sharingService.GetSharesForIp(remoteIp)
            .Select(s => new 
            { 
                alias = s.Alias, 
                path = s.LocalPath,
                allow_upload = s.AllowUpload,
                allow_download = s.AllowDownload
            })
            .ToList();
            
        return Ok(accessibleShares);
    }

    [HttpGet("tree/{alias}")]
    public IActionResult GetTree(string alias, [FromQuery] string path = "")
    {
        var remoteIp = GetRemoteIp();
        var share = _sharingService.GetShareForIp(alias, remoteIp);
        
        if (share == null)
        {
            _logger.LogWarning("AUDIT: Tree Access DENIED from {IP} to share {Alias}. Reason: Share not found or IP not allowed.", remoteIp, alias);
            return NotFound(new { message = "Share not found or access denied." });
        }

        if (!share.AllowDownload)
        {
            _logger.LogWarning("AUDIT: Tree Access DENIED from {IP} to share {Alias}. Reason: Download permission disabled.", remoteIp, alias);
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Browsing disabled for this share." });
        }

        var fullPath = _fileService.GetFullPath(share.LocalPath, path);
        if (!Directory.Exists(fullPath)) return NotFound(new { message = "Path not found." });

        var tree = _fileService.BuildTree(fullPath, path, share.Alias, $"/{alias}");
        return Ok(tree);
    }

    [HttpPost("upload/{alias}")]
    public async Task<IActionResult> Upload(string alias, [FromForm] UploadRequest request)
    {
        var remoteIp = GetRemoteIp();
        var share = _sharingService.GetShareForIp(alias, remoteIp);

        if (share == null)
        {
            _logger.LogWarning("AUDIT: Upload Access DENIED from {IP} to share {Alias}. Reason: Share not found or IP not allowed.", remoteIp, alias);
            return NotFound(new { message = "Share not found or access denied." });
        }

        if (!share.AllowUpload)
        {
            _logger.LogWarning("AUDIT: Upload Access DENIED from {IP} to share {Alias}. Reason: Upload permission disabled.", remoteIp, alias);
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Upload permission disabled for this share." });
        }

        if (request.File == null || request.File.Length == 0) return BadRequest(new { message = "File required." });

        var targetDir = _fileService.GetFullPath(share.LocalPath, request.Path ?? "");
        var fullFilePath = await _fileService.SaveFileAsync(targetDir, request.File);
        
        var senderName = Request.Headers["X-Sender-Name"].ToString() ?? "Unknown";
        _logger.LogInformation("AUDIT: Upload SUCCESS from {SenderName} ({IP}) to share {Alias}. File: {FileName}", 
            senderName, remoteIp, alias, request.File.FileName);

        var relativeSavedPath = Path.GetRelativePath(share.LocalPath, fullFilePath).Replace('\\', '/');
        return Ok(new { status = "success", path = $"/{alias}/{relativeSavedPath}" });
    }

    [HttpGet("exists/{alias}")]
    public IActionResult CheckExists(string alias, [FromQuery] string path)
    {
        var remoteIp = GetRemoteIp();
        var share = _sharingService.GetShareForIp(alias, remoteIp);

        if (share == null) return NotFound(new { message = "Share not found or access denied." });

        var fullPath = _fileService.GetFullPath(share.LocalPath, path);
        var exists = _fileService.PathExists(fullPath, out bool isDirectory);
        
        return Ok(new { exists, is_directory = isDirectory });
    }

    [HttpGet("download/{alias}")]
    public IActionResult DownloadFile(string alias, [FromQuery] string path)
    {
        var remoteIp = GetRemoteIp();
        var share = _sharingService.GetShareForIp(alias, remoteIp);

        if (share == null)
        {
            _logger.LogWarning("AUDIT: Download Access DENIED from {IP} to share {Alias}. Reason: Share not found or IP not allowed.", remoteIp, alias);
            return NotFound(new { message = "Share not found or access denied." });
        }

        if (!share.AllowDownload)
        {
            _logger.LogWarning("AUDIT: Download Access DENIED from {IP} to share {Alias}. Reason: Download permission disabled.", remoteIp, alias);
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Download permission disabled for this share." });
        }

        var fullPath = _fileService.GetFullPath(share.LocalPath, path);
        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound(new { message = "File not found." });
        }

        _logger.LogInformation("AUDIT: Download SUCCESS from {IP} from share {Alias}. Path: {Path}", remoteIp, alias, path);
        
        return PhysicalFile(fullPath, "application/octet-stream", Path.GetFileName(fullPath));
    }
}
