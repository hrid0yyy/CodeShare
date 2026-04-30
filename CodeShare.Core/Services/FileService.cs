using CodeShare.Interfaces;
using CodeShare.Models.DTOs;

namespace CodeShare.Services;

public class FileService : IFileService
{
    private readonly string _defaultRoot;

    public FileService(string? defaultRoot = null)
    {
        _defaultRoot = defaultRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CodeShare");
        Directory.CreateDirectory(_defaultRoot);
    }

    public string GetDefaultRoot() => _defaultRoot;

    public string? NormalizeRelativePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;

        var normalized = path.Trim().Replace('\\', '/').Trim('/');
        if (string.IsNullOrEmpty(normalized)) return string.Empty;

        if (normalized.StartsWith('/') || Path.IsPathRooted(normalized)) return null;

        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Any(segment => segment == "." || segment == "..")) return null;

        return Path.Combine(segments);
    }

    private static readonly string[] ReservedWindowsNames = 
    { 
        "CON", "PRN", "AUX", "NUL", 
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", 
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" 
    };

    public async Task<string> SaveFileAsync(string targetDirectory, IFormFile file)
    {
        Directory.CreateDirectory(targetDirectory);
        var fileName = Path.GetFileName(file.FileName);

        // Security Issue #23: Sanitize against Windows reserved names
        var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName).ToUpperInvariant();
        if (ReservedWindowsNames.Contains(nameWithoutExt))
        {
            fileName = "_" + fileName;
        }

        var fullFilePath = Path.Combine(targetDirectory, fileName);

        await using var stream = File.Create(fullFilePath);
        await file.CopyToAsync(stream);
        
        return fullFilePath;
    }

    public TreeNode BuildTree(string directoryPath, string relativePath, string rootName, string apiPathPrefix = "/")
    {
        return BuildTreeRecursive(directoryPath, relativePath, rootName, apiPathPrefix, 0);
    }

    private TreeNode BuildTreeRecursive(string directoryPath, string relativePath, string rootName, string apiPathPrefix, int depth)
    {
        // Performance Issue #27: Bound recursion depth
        if (depth > 10) 
        {
            return new TreeNode(Path.GetFileName(directoryPath), BuildApiPath(relativePath, apiPathPrefix), true, new List<TreeNode> { new TreeNode("[Truncated - Too Deep]", "", false, null) });
        }

        var directoryInfo = new DirectoryInfo(directoryPath);
        var children = new List<TreeNode>();

        try
        {
            foreach (var directory in directoryInfo.GetDirectories().OrderBy(d => d.Name))
            {
                var childRelativePath = CombineRelativePath(relativePath, directory.Name);
                children.Add(BuildTreeRecursive(directory.FullName, childRelativePath, rootName, apiPathPrefix, depth + 1));
                
                if (children.Count > 1000) // Bound file count
                {
                    children.Add(new TreeNode("[Truncated - Too Many Items]", "", false, null));
                    break;
                }
            }

            if (children.Count <= 1000)
            {
                foreach (var file in directoryInfo.GetFiles().OrderBy(f => f.Name))
                {
                    var childRelativePath = CombineRelativePath(relativePath, file.Name);
                    children.Add(new TreeNode(file.Name, BuildApiPath(childRelativePath, apiPathPrefix), false, null));

                    if (children.Count > 1000)
                    {
                        children.Add(new TreeNode("[Truncated - Too Many Items]", "", false, null));
                        break;
                    }
                }
            }
        }
        catch (UnauthorizedAccessException)
        {
            children.Add(new TreeNode("[Access Denied]", "", false, null));
        }

        var nodeName = string.IsNullOrEmpty(relativePath) ? rootName : directoryInfo.Name;
        var nodePath = string.IsNullOrEmpty(relativePath) ? apiPathPrefix : BuildApiPath(relativePath, apiPathPrefix);

        return new TreeNode(nodeName, nodePath, true, children);
    }

    public bool PathExists(string path, out bool isDirectory)
    {
        isDirectory = Directory.Exists(path);
        return isDirectory || File.Exists(path);
    }

    public string GetFullPath(string root, string relativePath)
    {
        return Path.Combine(root, relativePath.TrimStart('/', '\\'));
    }

    private static string CombineRelativePath(string left, string right)
    {
        return string.IsNullOrEmpty(left) ? right : Path.Combine(left, right);
    }

    private static string BuildApiPath(string relativePath, string prefix)
    {
        var path = relativePath.Replace('\\', '/').Trim('/');
        return (prefix.EndsWith("/") ? prefix : prefix + "/") + path;
    }
}
