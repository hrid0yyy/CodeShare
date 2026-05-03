using System.IO;
using ICSharpCode.AvalonEdit.Highlighting;

namespace CodeShare.Desktop.Helpers;

public static class LanguageHelper
{
    private static readonly HashSet<string> PreviewableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".cs", ".xaml", ".xml", ".csproj", ".sln",
        ".js", ".ts", ".json",
        ".md", ".txt",
        ".html", ".css",
        ".py", ".go", ".rs",
        ".java", ".cpp", ".c", ".h", ".hpp",
        ".yaml", ".yml", ".toml",
        ".sh", ".bat", ".ps1",
        ".sql", ".graphql",
        ".dockerfile", ".gitignore", ".editorconfig"
    };

    public static bool IsPreviewable(string fileName)
    {
        var ext = Path.GetExtension(fileName);
        return !string.IsNullOrEmpty(ext) && PreviewableExtensions.Contains(ext);
    }

    public static (IHighlightingDefinition? Highlighting, string Label) GetLanguage(string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var (name, label) = ext switch
        {
            ".cs" => ("C#", "C#"),
            ".xaml" => ("XML", "XAML"),
            ".xml" or ".csproj" or ".sln" => ("XML", "XML"),
            ".js" => ("JavaScript", "JavaScript"),
            ".ts" => ("JavaScript", "TypeScript"),
            ".json" => ("JavaScript", "JSON"),
            ".html" or ".htm" => ("HTML", "HTML"),
            ".css" => ("CSS", "CSS"),
            ".py" => ("Python", "Python"),
            ".java" => ("Java", "Java"),
            ".cpp" or ".c" or ".h" or ".hpp" => ("C++", "C/C++"),
            ".sql" => ("TSQL", "SQL"),
            ".md" => ("MarkDown", "Markdown"),
            ".php" => ("PHP", "PHP"),
            ".ps1" => ("PowerShell", "PowerShell"),
            _ => (null as string, ext.TrimStart('.').ToUpperInvariant()),
        };

        var highlighting = name != null
            ? HighlightingManager.Instance.GetDefinition(name)
            : null;

        return (highlighting, label);
    }
}
