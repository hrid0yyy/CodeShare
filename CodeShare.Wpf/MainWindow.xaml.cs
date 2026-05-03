using System.Windows;
using Wpf.Ui;
using Wpf.Ui.Abstractions;
using Wpf.Ui.Controls;

namespace CodeShare.Desktop;

public partial class MainWindow : FluentWindow
{
    private bool _isExplicitExit = false;

    public MainWindow(
        INavigationService navigationService,
        INavigationViewPageProvider pageProvider,
        ISnackbarService snackbarService,
        IContentDialogService contentDialogService)
    {
        InitializeComponent();

        navigationService.SetNavigationControl(RootNavigation);
        RootNavigation.SetPageProviderService(pageProvider);
        snackbarService.SetSnackbarPresenter(RootSnackbar);
        contentDialogService.SetDialogHost(RootContentDialogHost);

        Loaded += (_, _) => RootNavigation.Navigate(typeof(Views.TeammatesPage));
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!_isExplicitExit)
        {
            e.Cancel = true;
            this.Hide();
        }
        base.OnClosing(e);
    }

    private void TrayOpen_Click(object sender, RoutedEventArgs e)
    {
        this.Show();
        this.WindowState = WindowState.Normal;
        this.Activate();
    }

    private void TrayExit_Click(object sender, RoutedEventArgs e)
    {
        _isExplicitExit = true;
        Application.Current.Shutdown();
    }
}
