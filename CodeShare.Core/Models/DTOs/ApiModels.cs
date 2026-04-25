namespace CodeShare.Models.DTOs;

public class UsernameUpdate
{
    public string? Username { get; set; }
}

public class UploadRequest
{
    public IFormFile? File { get; set; }
    public string? Path { get; set; }
}

public record TreeNode(string Name, string Path, bool IsDirectory, List<TreeNode>? Children);

public record TeammateDto(string Name, string Ip);
