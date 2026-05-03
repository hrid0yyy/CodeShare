using System.IO;
using System.Windows.Media;
using CodeShare.Desktop.Helpers;
using Wpf.Ui.Controls;

namespace CodeShare.Desktop.Views;

public partial class FilePreviewWindow : FluentWindow
{
    public FilePreviewWindow(string fileName, string content)
    {
        InitializeComponent();

        FileNameText.Text = fileName;
        BreadcrumbText.Text = fileName;
        Editor.Text = content;
        Editor.Options.EnableHyperlinks = false;
        Editor.Options.HighlightCurrentLine = true;
        Editor.Options.EnableRectangularSelection = true;
        Editor.Options.IndentationSize = 4;
        Editor.Options.ConvertTabsToSpaces = true;
        EditorTheme.Apply(Editor);

        var (highlighting, label) = LanguageHelper.GetLanguage(fileName);
        EditorTheme.ApplyToHighlighting(highlighting);
        Editor.SyntaxHighlighting = highlighting;
        LanguageText.Text = label;
        StatusLanguageText.Text = label;

        SetFileIcon(fileName, label);

        Editor.TextArea.Caret.PositionChanged += (_, _) =>
        {
            var line = Editor.TextArea.Caret.Line;
            var col = Editor.TextArea.Caret.Column;
            StatusLineCol.Text = $"Ln {line}, Col {col}";
        };

        Title = $"{fileName} - CodeShare Preview";
    }

    private void SetFileIcon(string fileName, string label)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var (letter, color) = ext switch
        {
            ".cs" => ("C#", "#68217A"),
            ".xaml" or ".xml" or ".csproj" or ".sln" => ("<>", "#F1502F"),
            ".js" => ("JS", "#F7DF1E"),
            ".ts" => ("TS", "#3178C6"),
            ".json" => ("{}", "#5B5B5B"),
            ".py" => ("Py", "#3776AB"),
            ".go" => ("Go", "#00ADD8"),
            ".rs" => ("Rs", "#CE422B"),
            ".java" => ("Jv", "#ED8B00"),
            ".html" or ".htm" => ("<>", "#E44D26"),
            ".css" => ("#", "#264DE4"),
            ".md" => ("Md", "#555555"),
            ".sql" => ("Sq", "#CC7832"),
            ".cpp" or ".c" or ".h" or ".hpp" => ("C+", "#00599C"),
            ".sh" or ".bat" or ".ps1" => (">_", "#4EAA25"),
            ".yaml" or ".yml" => ("Ym", "#CB171E"),
            _ => (label.Length >= 2 ? label[..2] : label, "#2D7AD6"),
        };

        FileIconLetter.Text = letter;
        FileIconDot.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    }
}
