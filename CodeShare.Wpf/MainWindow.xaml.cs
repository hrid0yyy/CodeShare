using System.Windows;
using System.Windows.Controls;
using CodeShare.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace CodeShare.Wpf;

public partial class MainWindow : Window
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ISettingsService _settings;
    private bool _isExplicitExit = false;

    public MainWindow(IServiceProvider serviceProvider, ISettingsService settings)
    {
        _serviceProvider = serviceProvider;
        _settings = settings;
        InitializeComponent();
        
        // Default to Teammates view
        NavTeammates_Click(this, new RoutedEventArgs());
    }

    private void SetActivePage(Button activeBtn, string title)
    {
        BtnTeammates.IsEnabled = true;
        BtnShares.IsEnabled = true;
        BtnSettings.IsEnabled = true;
        
        activeBtn.IsEnabled = false;
        TxtPageTitle.Text = title;
    }

    private void NavTeammates_Click(object? sender, RoutedEventArgs? e)
    {
        SetActivePage(BtnTeammates, "Teammates");
        ContentGrid.Children.Clear();
        ContentGrid.Children.Add(_serviceProvider.GetRequiredService<Views.TeammatesView>());
    }

    private void NavShares_Click(object sender, RoutedEventArgs e)
    {
        SetActivePage(BtnShares, "My Shared Folders");
        ContentGrid.Children.Clear();
        ContentGrid.Children.Add(_serviceProvider.GetRequiredService<Views.SharesView>());
    }

    private void NavSettings_Click(object sender, RoutedEventArgs e)
    {
        SetActivePage(BtnSettings, "Settings");
        ContentGrid.Children.Clear();
        ContentGrid.Children.Add(_serviceProvider.GetRequiredService<Views.SettingsView>());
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
