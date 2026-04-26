using System.Text.Json.Serialization;

namespace CodeShare.Models.DTOs;

public class UsernameUpdate
{
    [JsonPropertyName("username")]
    public string? Username { get; set; }
}

public class UploadRequest
{
    [JsonIgnore]
    public IFormFile? File { get; set; }
    
    [JsonPropertyName("path")]
    public string? Path { get; set; }
}

public record TreeNode(
    [property: JsonPropertyName("name")] string Name, 
    [property: JsonPropertyName("path")] string Path, 
    [property: JsonPropertyName("is_directory")] bool IsDirectory, 
    [property: JsonPropertyName("children")] List<TreeNode>? Children);

public record TeammateDto(
    [property: JsonPropertyName("name")] string Name, 
    [property: JsonPropertyName("ip")] string Ip);
