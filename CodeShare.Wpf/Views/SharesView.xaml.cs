using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using CodeShare.Wpf.ViewModels;
using CodeShare.Models;

namespace CodeShare.Wpf.Views;

public partial class SharesView : UserControl
{
    private readonly SharesViewModel _viewModel;

    public SharesView(SharesViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog() == true)
        {
            PathBox.Text = dialog.FolderName;
            if (string.IsNullOrEmpty(AliasBox.Text))
            {
                AliasBox.Text = System.IO.Path.GetFileName(dialog.FolderName);
            }
        }
    }

    private async void CreateShare_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(AliasBox.Text) || string.IsNullOrWhiteSpace(PathBox.Text))
        {
            MessageBox.Show("Alias and Path are required.");
            return;
        }

        await _viewModel.AddShare(AliasBox.Text, PathBox.Text, AllowedIpsBox.Text, UploadCheck.IsChecked ?? false, DownloadCheck.IsChecked ?? true);
        
        // Clear fields
        AliasBox.Text = "";
        PathBox.Text = "";
        AllowedIpsBox.Text = "*";
    }

    private void RemoveShare_Click(object sender, RoutedEventArgs e)
    {
        var share = (sender as FrameworkElement)?.DataContext as ShareEntry;
        if (share != null)
        {
            if (share.Alias == "default")
            {
                MessageBox.Show("Cannot remove the default share.");
                return;
            }
            _viewModel.RemoveShare(share.Alias);
        }
    }
}
