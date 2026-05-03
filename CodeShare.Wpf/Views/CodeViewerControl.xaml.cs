using System.Windows;
using System.Windows.Controls;
using CodeShare.Wpf.Helpers;

namespace CodeShare.Wpf.Views;

public partial class CodeViewerControl : UserControl
{
    public CodeViewerControl()
    {
        InitializeComponent();
        Editor.Options.EnableHyperlinks = false;
        Editor.Options.HighlightCurrentLine = true;
    }

    public void SetContent(string fileName, string content)
    {
        var (highlighting, label) = LanguageHelper.GetLanguage(fileName);

        FileNameText.Text = fileName;
        LanguageText.Text = label;
        Editor.SyntaxHighlighting = highlighting;
        Editor.Text = content;

        PlaceholderPanel.Visibility = Visibility.Collapsed;
        LoadingPanel.Visibility = Visibility.Collapsed;
        ErrorPanel.Visibility = Visibility.Collapsed;
        EditorPanel.Visibility = Visibility.Visible;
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
