using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using CodeShare.Interfaces;
using CodeShare.Desktop.Commands;
using Wpf.Ui;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace CodeShare.Desktop.ViewModels;

public class SettingsViewModel : INotifyPropertyChanged
{
    private readonly ISettingsService _settings;
    private readonly ISnackbarService _snackbarService;
    private string _developerName = string.Empty;
    private string _selectedTheme = "Dark";

    public string DeveloperName
    {
        get => _developerName;
        set { _developerName = value; OnPropertyChanged(); }
    }

    public string SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (_selectedTheme != value)
            {
                _selectedTheme = value;
                OnPropertyChanged();
                ApplyTheme();
            }
        }
    }

    public string[] AvailableThemes { get; } = ["Light", "Dark"];

    public ICommand SaveCommand { get; }

    public SettingsViewModel(ISettingsService settings, ISnackbarService snackbarService)
    {
        _settings = settings;
        _snackbarService = snackbarService;
        _developerName = _settings.DeveloperName;

        var currentTheme = ApplicationThemeManager.GetAppTheme();
        _selectedTheme = currentTheme == ApplicationTheme.Light ? "Light" : "Dark";

        SaveCommand = new RelayCommand(_ => ExecuteSave(), _ => !string.IsNullOrWhiteSpace(DeveloperName));
    }

    private void ExecuteSave()
    {
        if (string.IsNullOrWhiteSpace(DeveloperName))
        {
            _snackbarService.Show("Validation", "Username cannot be empty.",
                ControlAppearance.Caution, new SymbolIcon(SymbolRegular.Warning24),
                TimeSpan.FromSeconds(3));
            return;
        }

        _settings.DeveloperName = DeveloperName;
        _snackbarService.Show("Settings", "Settings saved successfully.",
            ControlAppearance.Success, new SymbolIcon(SymbolRegular.Checkmark24),
            TimeSpan.FromSeconds(3));
    }

    private void ApplyTheme()
    {
        var theme = SelectedTheme == "Light" ? ApplicationTheme.Light : ApplicationTheme.Dark;
        ApplicationThemeManager.Apply(theme);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
