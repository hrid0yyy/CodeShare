using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using System.Windows.Input;
using CodeShare.Interfaces;
using CodeShare.Models.DTOs;
using Microsoft.Win32;
using System.IO;

using CodeShare.Desktop.Commands;
using CodeShare.Desktop.Helpers;
using CodeShare.Desktop.Views;
using Serilog;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace CodeShare.Desktop.ViewModels;

public class TeammatesViewModel : INotifyPropertyChanged
{
    private readonly IPeerService _peerService;
    private readonly ISnackbarService _snackbarService;
    private readonly DispatcherTimer _timer;
    private TeammateDto? _selectedTeammate;
    private ObservableCollection<ShareDiscoveryDto> _selectedTeammateShares = new();
    private ShareDiscoveryDto? _selectedShare;
    private TreeNode? _currentShareTree;
    private string? _viewedFileContent;
    private string? _viewedFileName;
    private bool _isLoadingContent;
    private string? _viewError;

    public ICommand DownloadCommand { get; }
    public ICommand PreviewCommand { get; }
    public ICommand ViewFileInlineCommand { get; }
    public ICommand UploadCommand { get; }
    public ICommand SendFilesCommand { get; }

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
                _ = LoadSharesForSelectedTeammate().ContinueWith(t => { if (t.IsFaulted) Log.Error(t.Exception, "Error loading teammate shares"); });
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
                _ = LoadTreeForSelectedShare().ContinueWith(t => { if (t.IsFaulted) Log.Error(t.Exception, "Error loading share tree"); });
            }
        }
    }

    public TreeNode? CurrentShareTree
    {
        get => _currentShareTree;
        set { _currentShareTree = value; OnPropertyChanged(); }
    }

    public string? ViewedFileContent
    {
        get => _viewedFileContent;
        set { _viewedFileContent = value; OnPropertyChanged(); }
    }

    public string? ViewedFileName
    {
        get => _viewedFileName;
        set { _viewedFileName = value; OnPropertyChanged(); }
    }

    public bool IsLoadingContent
    {
        get => _isLoadingContent;
        set { _isLoadingContent = value; OnPropertyChanged(); }
    }

    public string? ViewError
    {
        get => _viewError;
        set { _viewError = value; OnPropertyChanged(); }
    }

    public TeammatesViewModel(IPeerService peerService, ISnackbarService snackbarService)
    {
        _peerService = peerService;
        _snackbarService = snackbarService;

        DownloadCommand = new RelayCommand(async (p) => await ExecuteDownload(p), (p) => p is TreeNode node && !node.IsDirectory && SelectedShare?.AllowDownload == true);
        PreviewCommand = new RelayCommand(async (p) => await ExecutePreview(p), (p) => p is TreeNode node && !node.IsDirectory && SelectedShare?.AllowDownload == true && LanguageHelper.IsPreviewable(node.Name));
        ViewFileInlineCommand = new RelayCommand(async (p) => await ExecuteViewInline(p), (p) => p is TreeNode node && !node.IsDirectory && SelectedShare?.AllowDownload == true && LanguageHelper.IsPreviewable(node.Name));
        UploadCommand = new RelayCommand(async (_) => await ExecuteUpload(), (_) => SelectedShare?.AllowUpload == true);
        SendFilesCommand = new RelayCommand(async (p) => await ExecuteSendFiles(p));

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(30)
        };
        _timer.Tick += async (s, e) => await RefreshTeammates();
        _timer.Start();

        _ = RefreshTeammates();
    }

    private async Task ExecuteViewInline(object? parameter)
    {
        if (parameter is not TreeNode node || SelectedTeammate == null || SelectedShare == null) return;

        IsLoadingContent = true;
        ViewError = null;

        try
        {
            var (content, error) = await _peerService.TryGetFileContentAsync(SelectedTeammate.Name, SelectedShare.Alias, node.Path);
            if (error != null)
            {
                ViewError = error;
                ViewedFileContent = null;
                ViewedFileName = null;
            }
            else
            {
                ViewedFileName = node.Name;
                ViewedFileContent = content;
                ViewError = null;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to view file {File}", node.Name);
            ViewError = $"Failed to load file: {ex.Message}";
        }
        finally
        {
            IsLoadingContent = false;
        }
    }

    private async Task ExecutePreview(object? parameter)
    {
        if (parameter is not TreeNode node || SelectedTeammate == null || SelectedShare == null) return;

        try
        {
            var content = await _peerService.GetFileContentAsync(SelectedTeammate.Name, SelectedShare.Alias, node.Path);
            if (content.StartsWith("Error:"))
            {
                _snackbarService.Show("Preview Error", content,
                    ControlAppearance.Danger, new SymbolIcon(SymbolRegular.ErrorCircle24),
                    TimeSpan.FromSeconds(4));
                return;
            }

            var previewWindow = new FilePreviewWindow(node.Name, content);
            previewWindow.Show();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to preview file {File}", node.Name);
            _snackbarService.Show("Error", $"Failed to preview file: {ex.Message}",
                ControlAppearance.Danger, new SymbolIcon(SymbolRegular.ErrorCircle24),
                TimeSpan.FromSeconds(4));
        }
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
            _snackbarService.Show("Download", result,
                ControlAppearance.Success, new SymbolIcon(SymbolRegular.ArrowDownload24),
                TimeSpan.FromSeconds(4));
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
                _snackbarService.Show("Upload", result,
                    ControlAppearance.Success, new SymbolIcon(SymbolRegular.ArrowUpload24),
                    TimeSpan.FromSeconds(3));
            }
            _ = LoadTreeForSelectedShare().ContinueWith(t => { if (t.IsFaulted) Log.Error(t.Exception, "Error refreshing share tree after upload"); });
        }
    }

    private async Task ExecuteSendFiles(object? parameter)
    {
        if (parameter is not object[] values || values.Length != 2) return;

        var files = values[0] as string[];
        var teammate = values[1] as TeammateDto;

        if (teammate != null && files != null && files.Length > 0)
        {
            foreach (var file in files)
            {
                var result = await _peerService.SendFileAsync(file, teammate.Name);
                _snackbarService.Show("File Transfer", result,
                    ControlAppearance.Success, new SymbolIcon(SymbolRegular.Send24),
                    TimeSpan.FromSeconds(3));
            }
        }
    }

    private async Task LoadSharesForSelectedTeammate()
    {
        if (SelectedTeammate == null)
        {
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                SelectedTeammateShares.Clear();
                SelectedShare = null;
            });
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
        try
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
                    else if (existing.Name != d.Name)
                    {
                        var index = Teammates.IndexOf(existing);
                        Teammates[index] = d;
                    }
                }
            });
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error refreshing teammates");
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
