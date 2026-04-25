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

    public async Task<string> SaveFileAsync(string targetDirectory, IFormFile file)
    {
        Directory.CreateDirectory(targetDirectory);
        var fileName = Path.GetFileName(file.FileName);
        var fullFilePath = Path.Combine(targetDirectory, fileName);

        await using var stream = File.Create(fullFilePath);
        await file.CopyToAsync(stream);
        
        return fullFilePath;
    }

    public TreeNode BuildTree(string directoryPath, string relativePath, string rootName, string apiPathPrefix = "/")
    {
        var directoryInfo = new DirectoryInfo(directoryPath);
        var children = new List<TreeNode>();

        foreach (var directory in directoryInfo.GetDirectories().OrderBy(d => d.Name))
        {
            var childRelativePath = CombineRelativePath(relativePath, directory.Name);
            children.Add(BuildTree(directory.FullName, childRelativePath, rootName, apiPathPrefix));
        }

        foreach (var file in directoryInfo.GetFiles().OrderBy(f => f.Name))
        {
            var childRelativePath = CombineRelativePath(relativePath, file.Name);
            children.Add(new TreeNode(file.Name, BuildApiPath(childRelativePath, apiPathPrefix), false, null));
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
