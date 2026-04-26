using System.Windows;
using System.Windows.Controls;
using CodeShare.Interfaces;
using CodeShare.Models.DTOs;
using CodeShare.Wpf.ViewModels;

namespace CodeShare.Wpf.Views;

public partial class TeammatesView : UserControl
{
    private readonly IPeerService _peerService;

    public TeammatesView(TeammatesViewModel viewModel, IPeerService peerService)
    {
        InitializeComponent();
        DataContext = viewModel;
        _peerService = peerService;
    }

    private async void Teammate_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            var teammate = (sender as FrameworkElement)?.DataContext as TeammateDto;

            if (teammate != null && files.Length > 0)
            {
                foreach (var file in files)
                {
                    // Show some UI feedback?
                    var result = await _peerService.SendFileAsync(file, teammate.Name);
                    MessageBox.Show(result, "File Transfer");
                }
            }
        }
    }
}
