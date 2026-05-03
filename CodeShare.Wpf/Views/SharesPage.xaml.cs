using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using CodeShare.Desktop.ViewModels;
using CodeShare.Models;
using Wpf.Ui;
using Wpf.Ui.Controls;
using Wpf.Ui.Extensions;

namespace CodeShare.Desktop.Views;

public partial class SharesPage : Page
{
    private readonly SharesViewModel _viewModel;
    private readonly ISnackbarService _snackbarService;
    private readonly IContentDialogService _contentDialogService;

    public SharesPage(SharesViewModel viewModel, ISnackbarService snackbarService, IContentDialogService contentDialogService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _snackbarService = snackbarService;
        _contentDialogService = contentDialogService;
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
            _snackbarService.Show("Validation", "Alias and Path are required.",
                ControlAppearance.Caution, new SymbolIcon(SymbolRegular.Warning24),
                TimeSpan.FromSeconds(3));
            return;
        }

        await _viewModel.AddShare(AliasBox.Text, PathBox.Text, AllowedIpsBox.Text,
            UploadSwitch.IsChecked ?? false, DownloadSwitch.IsChecked ?? true);

        AliasBox.Text = "";
        PathBox.Text = "";
        AllowedIpsBox.Text = "*";

        _snackbarService.Show("Share Created", "Your folder is now shared on the network.",
            ControlAppearance.Success, new SymbolIcon(SymbolRegular.Checkmark24),
            TimeSpan.FromSeconds(3));
    }

    private async void RemoveShare_Click(object sender, RoutedEventArgs e)
    {
        var share = (sender as FrameworkElement)?.DataContext as ShareEntry;
        if (share == null) return;

        if (share.Alias == "default")
        {
            _snackbarService.Show("Cannot Remove", "The default share cannot be removed.",
                ControlAppearance.Caution, new SymbolIcon(SymbolRegular.Warning24),
                TimeSpan.FromSeconds(3));
            return;
        }

        var result = await _contentDialogService.ShowSimpleDialogAsync(
            new SimpleContentDialogCreateOptions
            {
                Title = "Stop Sharing?",
                Content = $"Are you sure you want to stop sharing \"{share.Alias}\"?",
                PrimaryButtonText = "Stop Sharing",
                CloseButtonText = "Cancel"
            });

        if (result == ContentDialogResult.Primary)
        {
            _viewModel.RemoveShare(share.Alias);
            _snackbarService.Show("Share Removed", $"\"{share.Alias}\" is no longer shared.",
                ControlAppearance.Info, new SymbolIcon(SymbolRegular.Delete24),
                TimeSpan.FromSeconds(3));
        }
    }
}
