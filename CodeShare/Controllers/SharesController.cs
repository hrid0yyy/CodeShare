using Microsoft.AspNetCore.Mvc;

namespace CodeShare.Controllers;

[ApiController]
[Route("api/shares")]
public class SharesController : ControllerBase
{
    private readonly SharingService _sharingService;
    private readonly ILogger<SharesController> _logger;

    public SharesController(SharingService sharingService, ILogger<SharesController> logger)
    {
        _sharingService = sharingService;
        _logger = logger;
    }

    private string GetRemoteIp() => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    [HttpGet("tree/{alias}")]
    public IActionResult GetTree(string alias, [FromQuery] string path = "")
    {
        var remoteIp = GetRemoteIp();
        var share = _sharingService.GetShareForIp(alias, remoteIp);
        
        if (share == null)
        {
            _logger.LogWarning("Access denied for IP {IP} to share {Alias}", remoteIp, alias);
            return NotFound(new { message = "Share not found or access denied." });
        }

        var fullPath = Path.Combine(share.LocalPath, path.TrimStart('/', '\\'));
        if (!Directory.Exists(fullPath)) return NotFound(new { message = "Path not found." });

        var tree = BuildTree(fullPath, path, share.LocalPath, alias);
        return Ok(tree);
    }

    [HttpPost("upload/{alias}")]
    public async Task<IActionResult> Upload(string alias, [FromForm] UploadRequest request)
    {
        var remoteIp = GetRemoteIp();
        var share = _sharingService.GetShareForIp(alias, remoteIp);

        if (share == null)
        {
            _logger.LogWarning("Access denied for IP {IP} to share {Alias}", remoteIp, alias);
            return NotFound(new { message = "Share not found or access denied." });
        }

        if (request.File == null || request.File.Length == 0) return BadRequest(new { message = "File required." });

        var targetDir = Path.Combine(share.LocalPath, (request.Path ?? "").TrimStart('/', '\\'));
        Directory.CreateDirectory(targetDir);

        var filePath = Path.Combine(targetDir, request.File.FileName);
        
        // Log who is sending the file (for informational purposes)
        var senderName = Request.Headers["X-Sender-Name"].ToString() ?? "Unknown";
        _logger.LogInformation("Receiving file {FileName} from {SenderName} ({IP}) to share {Alias}", 
            request.File.FileName, senderName, remoteIp, alias);

        await using (var stream = System.IO.File.Create(filePath))
        {
            await request.File.CopyToAsync(stream);
        }

        return Ok(new { status = "success", path = $"/{alias}/{(request.Path ?? "").Trim('/')}/{request.File.FileName}".Replace("//", "/") });
    }

    [HttpGet("exists/{alias}")]
    public IActionResult CheckExists(string alias, [FromQuery] string path)
    {
        var remoteIp = GetRemoteIp();
        var share = _sharingService.GetShareForIp(alias, remoteIp);

        if (share == null) return NotFound(new { message = "Share not found or access denied." });

        var fullPath = Path.Combine(share.LocalPath, path.TrimStart('/', '\\'));
        var exists = System.IO.File.Exists(fullPath) || Directory.Exists(fullPath);
        
        return Ok(new { exists, is_directory = Directory.Exists(fullPath) });
    }

    private TreeNode BuildTree(string currentPath, string relativePath, string rootPath, string alias)
    {
        var info = new DirectoryInfo(currentPath);
        var children = new List<TreeNode>();

        foreach (var dir in info.GetDirectories())
        {
            children.Add(BuildTree(dir.FullName, Path.Combine(relativePath, dir.Name), rootPath, alias));
        }

        foreach (var file in info.GetFiles())
        {
            children.Add(new TreeNode(file.Name, $"/{alias}/{Path.Combine(relativePath, file.Name)}".Replace("\\", "/"), false, null));
        }

        return new TreeNode(info.Name, $"/{alias}/{relativePath}".Replace("\\", "/"), true, children);
    }

    public class UploadRequest
    {
        public IFormFile? File { get; set; }
        public string? Path { get; set; }
    }

    private record TreeNode(string name, string path, bool is_directory, List<TreeNode>? children);
}
