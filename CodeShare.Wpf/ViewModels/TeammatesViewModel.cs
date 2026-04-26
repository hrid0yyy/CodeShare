using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Threading;
using CodeShare.Interfaces;
using CodeShare.Models.DTOs;

namespace CodeShare.Wpf.ViewModels;

public class TeammatesViewModel : INotifyPropertyChanged
{
    private readonly IPeerService _peerService;
    private readonly DispatcherTimer _timer;

    public ObservableCollection<TeammateDto> Teammates { get; } = new();

    public TeammatesViewModel(IPeerService peerService)
    {
        _peerService = peerService;
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        _timer.Tick += async (s, e) => await RefreshTeammates();
        _timer.Start();

        _ = RefreshTeammates();
    }

    public async Task RefreshTeammates()
    {
        var discovered = await _peerService.DiscoverTeammatesAsync();
        
        // Update collection on UI thread
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            // Simple sync for now: clear and add
            // In a real app, we'd do a more surgical merge
            Teammates.Clear();
            foreach (var t in discovered)
            {
                Teammates.Add(t);
            }
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
