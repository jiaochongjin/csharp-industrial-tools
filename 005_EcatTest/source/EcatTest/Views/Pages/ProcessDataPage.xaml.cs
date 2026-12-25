using System.Windows;
using System.Windows.Controls;
using EcatTest.ViewModels;

namespace EcatTest.Views.Pages;

public partial class ProcessDataPage : Page
{
    private readonly ProcessDataViewModel _viewModel;

    public ProcessDataPage(ProcessDataViewModel viewModel)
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
}