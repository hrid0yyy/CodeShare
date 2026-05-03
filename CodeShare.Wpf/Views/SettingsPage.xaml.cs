using System.Windows.Controls;
using CodeShare.Desktop.ViewModels;

namespace CodeShare.Desktop.Views;

public partial class SettingsPage : Page
{
    public SettingsPage(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
