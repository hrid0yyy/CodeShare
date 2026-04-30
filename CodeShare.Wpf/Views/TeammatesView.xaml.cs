using System.Windows;
using System.Windows.Controls;
using CodeShare.Interfaces;
using CodeShare.Models.DTOs;
using CodeShare.Wpf.ViewModels;

namespace CodeShare.Wpf.Views;

public partial class TeammatesView : UserControl
{
    private readonly TeammatesViewModel _viewModel;

    public TeammatesView(TeammatesViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        _viewModel = viewModel;
    }

    private void Teammate_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            var teammate = (sender as FrameworkElement)?.DataContext as TeammateDto;

            if (teammate != null && files.Length > 0)
            {
                if (_viewModel.SendFilesCommand.CanExecute(null))
                {
                    _viewModel.SendFilesCommand.Execute(new object[] { files, teammate });
                }
            }
        }
    }
}
