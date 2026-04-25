namespace CodeShare.Models;

public class ShareEntry
{
    public required string Alias { get; set; }
    public required string LocalPath { get; set; }
    public List<string> AllowedIps { get; set; } = new();
    
    // New Permission Flags
    public bool AllowUpload { get; set; } = false;
    public bool AllowDownload { get; set; } = false;
}
