using System.ComponentModel;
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

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(TeammatesViewModel.IsLoadingContent):
                Dispatcher.Invoke(() => InlineViewer.ShowLoading(_viewModel.IsLoadingContent));
                break;

            case nameof(TeammatesViewModel.ViewedFileContent):
                Dispatcher.Invoke(() =>
                {
                    if (_viewModel.ViewedFileContent != null && _viewModel.ViewedFileName != null)
                        InlineViewer.SetContent(_viewModel.ViewedFileName, _viewModel.ViewedFileContent);
                });
                break;

            case nameof(TeammatesViewModel.ViewError):
                Dispatcher.Invoke(() =>
                {
                    if (_viewModel.ViewError != null)
                        InlineViewer.ShowError(_viewModel.ViewError);
                });
                break;

            case nameof(TeammatesViewModel.CurrentShareTree):
                Dispatcher.Invoke(() => InlineViewer.ShowPlaceholder());
                break;
        }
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
