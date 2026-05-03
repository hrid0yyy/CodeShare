using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using CodeShare.Interfaces;
using CodeShare.Models;

namespace CodeShare.Desktop.ViewModels;

public class SharesViewModel : INotifyPropertyChanged
{
    private readonly ISharingService _sharingService;
    private readonly IPeerService _peerService;

    public ObservableCollection<ShareEntry> Shares { get; } = new();

    public SharesViewModel(ISharingService sharingService, IPeerService peerService)
    {
        _sharingService = sharingService;
        _peerService = peerService;
        RefreshShares();
    }

    public void RefreshShares()
    {
        var current = _sharingService.GetShares();
        Shares.Clear();
        foreach (var s in current)
        {
            Shares.Add(s);
        }
    }

    public async Task AddShare(string alias, string localPath, string allowedTargets, bool upload, bool download)
    {
        var targets = allowedTargets.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();
        if (targets.Count == 0) targets.Add("*");

        var allowedIps = await _peerService.ResolveTargetsAsync(targets);

        if (_sharingService.AddShare(alias, localPath, allowedIps, upload, download))
        {
            RefreshShares();
        }
    }

    public void RemoveShare(string alias)
    {
        if (_sharingService.RemoveShare(alias))
        {
            RefreshShares();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
