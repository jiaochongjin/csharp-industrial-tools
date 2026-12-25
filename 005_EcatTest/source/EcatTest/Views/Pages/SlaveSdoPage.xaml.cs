using System.Windows;
using System.Windows.Controls;
using EcatTest.Core.Models;
using EcatTest.ViewModels;

namespace EcatTest.Views.Pages;

public partial class SlaveSdoPage : Page
{
    private readonly SlaveSdoViewModel _viewModel;

    public SlaveSdoPage(SlaveSdoViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel.Initialize();
    }

    private void ObjectTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        _viewModel.SelectedObjectNode = e.NewValue as EsiObjectNode;
    }

    private void ObjectTree_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (ObjectTree.SelectedItem is EsiObjectNode node)
        {
            _viewModel.FillFromObjectNode(node);
            e.Handled = true;
        }
    }

    private void EsiDropArea_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void EsiDropArea_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
        {
            e.Handled = true;
            await _viewModel.ImportPathsAsync(paths);
        }
    }
}