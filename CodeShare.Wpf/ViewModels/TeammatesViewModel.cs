using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using System.Windows.Input;
using CodeShare.Interfaces;
using CodeShare.Models.DTOs;
using Microsoft.Win32;
using System.IO;

namespace CodeShare.Wpf.ViewModels;

public class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Predicate<object?>? _canExecute;

    public RelayCommand(Action<object?> execute, Predicate<object?>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);
}

public class TeammatesViewModel : INotifyPropertyChanged
{
    private readonly IPeerService _peerService;
    private readonly DispatcherTimer _timer;
    private TeammateDto? _selectedTeammate;
    private ObservableCollection<ShareDiscoveryDto> _selectedTeammateShares = new();
    private ShareDiscoveryDto? _selectedShare;
    private TreeNode? _currentShareTree;

    public ICommand DownloadCommand { get; }
    public ICommand UploadCommand { get; }

    public ObservableCollection<TeammateDto> Teammates { get; } = new();

    public TeammateDto? SelectedTeammate
    {
        get => _selectedTeammate;
        set
        {
            if (_selectedTeammate != value)
            {
                _selectedTeammate = value;
                OnPropertyChanged();
                _ = LoadSharesForSelectedTeammate();
            }
        }
    }

    public ObservableCollection<ShareDiscoveryDto> SelectedTeammateShares
    {
        get => _selectedTeammateShares;
        set { _selectedTeammateShares = value; OnPropertyChanged(); }
    }

    public ShareDiscoveryDto? SelectedShare
    {
        get => _selectedShare;
        set
        {
            if (_selectedShare != value)
            {
                _selectedShare = value;
                OnPropertyChanged();
                _ = LoadTreeForSelectedShare();
            }
        }
    }

    public TreeNode? CurrentShareTree
    {
        get => _currentShareTree;
        set { _currentShareTree = value; OnPropertyChanged(); }
    }

    public TeammatesViewModel(IPeerService peerService)
    {
        _peerService = peerService;
        
        DownloadCommand = new RelayCommand(async (p) => await ExecuteDownload(p), (p) => p is TreeNode node && !node.IsDirectory && SelectedShare?.AllowDownload == true);
        UploadCommand = new RelayCommand(async (_) => await ExecuteUpload(), (_) => SelectedShare?.AllowUpload == true);

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        _timer.Tick += async (s, e) => await RefreshTeammates();
        _timer.Start();

        _ = RefreshTeammates();
    }

    private async Task ExecuteDownload(object? parameter)
    {
        if (parameter is not TreeNode node || SelectedTeammate == null || SelectedShare == null) return;

        var dialog = new OpenFolderDialog
        {
            Title = "Select Destination Folder"
        };

        if (dialog.ShowDialog() == true)
        {
            var result = await _peerService.DownloadFileAsync(SelectedTeammate.Name, SelectedShare.Alias, node.Path, dialog.FolderName);
            System.Windows.MessageBox.Show(result, "Download");
        }
    }

    private async Task ExecuteUpload()
    {
        if (SelectedTeammate == null || SelectedShare == null) return;

        var dialog = new OpenFileDialog
        {
            Title = "Select File to Upload",
            Multiselect = true
        };

        if (dialog.ShowDialog() == true)
        {
            foreach (var fileName in dialog.FileNames)
            {
                var result = await _peerService.SendFileAsync(fileName, SelectedTeammate.Name, SelectedShare.Alias);
                System.Windows.MessageBox.Show(result, "Upload");
            }
            _ = LoadTreeForSelectedShare(); // Refresh tree
        }
    }

    private async Task LoadSharesForSelectedTeammate()
    {
        if (SelectedTeammate == null)
        {
            SelectedTeammateShares.Clear();
            SelectedShare = null;
            return;
        }

        var shares = await _peerService.ListTeammateSharesAsync(SelectedTeammate.Name);
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            SelectedTeammateShares.Clear();
            foreach (var s in shares) SelectedTeammateShares.Add(s);
        });
    }

    private async Task LoadTreeForSelectedShare()
    {
        if (SelectedTeammate == null || SelectedShare == null)
        {
            CurrentShareTree = null;
            return;
        }

        var tree = await _peerService.GetTeammateShareTreeAsync(SelectedTeammate.Name, SelectedShare.Alias);
        CurrentShareTree = tree;
    }

    public async Task RefreshTeammates()
    {
        var discovered = await _peerService.DiscoverTeammatesAsync();
        
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var toRemove = Teammates.Where(t => !discovered.Any(d => d.Ip == t.Ip)).ToList();
            foreach (var t in toRemove) Teammates.Remove(t);

            foreach (var d in discovered)
            {
                var existing = Teammates.FirstOrDefault(t => t.Ip == d.Ip);
                if (existing == null)
                {
                    Teammates.Add(d);
                }
                // No update needed for record types with init-only properties
            }
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
