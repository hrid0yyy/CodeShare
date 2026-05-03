using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CodeShare.Models.DTOs;
using CodeShare.Desktop.ViewModels;

namespace CodeShare.Desktop.Views;

public partial class TeammatesPage : Page
{
    private readonly TeammatesViewModel _viewModel;

    public TeammatesPage(TeammatesViewModel viewModel)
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

    private void ShareCard_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is ShareDiscoveryDto share)
        {
            _viewModel.SelectedShare = share;
        }
    }

    private void TeammatesList_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        var listBox = sender as ListBox;
        if (listBox == null) return;

        var clickedItem = GetListBoxItemFromPoint(listBox, e.GetPosition(listBox));
        if (clickedItem == null)
        {
            listBox.SelectedItem = null;
            _viewModel.SelectedTeammate = null;
        }
    }

    private static ListBoxItem? GetListBoxItemFromPoint(ListBox listBox, Point point)
    {
        var element = listBox.InputHitTest(point) as DependencyObject;
        while (element != null)
        {
            if (element is ListBoxItem item)
                return item;
            element = VisualTreeHelper.GetParent(element);
        }
        return null;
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
