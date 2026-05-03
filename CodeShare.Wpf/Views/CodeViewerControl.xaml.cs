using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CodeShare.Desktop.Helpers;

namespace CodeShare.Desktop.Views;

public partial class CodeViewerControl : UserControl
{
    public CodeViewerControl()
    {
        InitializeComponent();
        Editor.Options.EnableHyperlinks = false;
        Editor.Options.HighlightCurrentLine = true;
        Editor.Options.EnableRectangularSelection = true;
        Editor.Options.IndentationSize = 4;
        Editor.Options.ConvertTabsToSpaces = true;
        Editor.Options.ShowColumnRuler = true;
        Editor.Options.ColumnRulerPosition = 80;
        Editor.TextArea.Caret.PositionChanged += (_, _) => UpdateLineCol();
        EditorTheme.Apply(Editor);
    }

    public void SetContent(string fileName, string content)
    {
        var (highlighting, label) = LanguageHelper.GetLanguage(fileName);

        EditorTheme.ApplyToHighlighting(highlighting);

        FileNameText.Text = fileName;
        LanguageText.Text = label;
        StatusLanguageText.Text = label;
        BreadcrumbText.Text = fileName;
        Editor.SyntaxHighlighting = highlighting;
        Editor.Text = content;

        SetFileIcon(fileName, label);
        UpdateLineCol();

        PlaceholderPanel.Visibility = Visibility.Collapsed;
        LoadingPanel.Visibility = Visibility.Collapsed;
        ErrorPanel.Visibility = Visibility.Collapsed;
        EditorPanel.Visibility = Visibility.Visible;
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

    private void UpdateLineCol()
    {
        if (Editor.TextArea?.Caret != null)
        {
            var line = Editor.TextArea.Caret.Line;
            var col = Editor.TextArea.Caret.Column;
            StatusLineCol.Text = $"Ln {line}, Col {col}";
        }
    }

    public void ShowLoading(bool isLoading)
    {
        if (isLoading)
        {
            PlaceholderPanel.Visibility = Visibility.Collapsed;
            ErrorPanel.Visibility = Visibility.Collapsed;
            EditorPanel.Visibility = Visibility.Collapsed;
            LoadingPanel.Visibility = Visibility.Visible;
        }
        else
        {
            LoadingPanel.Visibility = Visibility.Collapsed;
        }
    }

    public void ShowError(string message)
    {
        ErrorText.Text = message;
        PlaceholderPanel.Visibility = Visibility.Collapsed;
        LoadingPanel.Visibility = Visibility.Collapsed;
        EditorPanel.Visibility = Visibility.Collapsed;
        ErrorPanel.Visibility = Visibility.Visible;
    }

    public void ShowPlaceholder()
    {
        EditorPanel.Visibility = Visibility.Collapsed;
        LoadingPanel.Visibility = Visibility.Collapsed;
        ErrorPanel.Visibility = Visibility.Collapsed;
        PlaceholderPanel.Visibility = Visibility.Visible;
    }
}
