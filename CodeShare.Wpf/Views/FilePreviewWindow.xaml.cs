using System.Windows;
using CodeShare.Wpf.Helpers;

namespace CodeShare.Wpf.Views;

public partial class FilePreviewWindow : Window
{
    public FilePreviewWindow(string fileName, string content)
    {
        InitializeComponent();

        FileNameText.Text = fileName;
        Editor.Text = content;
        Editor.Options.EnableHyperlinks = false;
        Editor.Options.HighlightCurrentLine = true;

        var (highlighting, label) = LanguageHelper.GetLanguage(fileName);
        Editor.SyntaxHighlighting = highlighting;
        LanguageText.Text = label;
    }
}
