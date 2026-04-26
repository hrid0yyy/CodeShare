using System.Windows;
using System.Windows.Controls;
using CodeShare.Interfaces;

namespace CodeShare.Wpf.Views;

public partial class SettingsView : UserControl
{
    private readonly ISettingsService _settings;

    public SettingsView(ISettingsService settings)
    {
        InitializeComponent();
        _settings = settings;
        UsernameBox.Text = _settings.DeveloperName;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(UsernameBox.Text))
        {
            MessageBox.Show("Username cannot be empty.");
            return;
        }

        _settings.DeveloperName = UsernameBox.Text;
        MessageBox.Show("Settings saved!");
    }
}
