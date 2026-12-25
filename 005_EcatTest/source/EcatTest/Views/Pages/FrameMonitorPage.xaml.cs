using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using EcatTest.Core.Models;
using EcatTest.ViewModels;

namespace EcatTest.Views.Pages;

public partial class FrameMonitorPage : Page
{
    private readonly FrameMonitorViewModel _viewModel;
    private bool _scrollPending;

    public FrameMonitorPage(FrameMonitorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel.Initialize();
        _viewModel.DisplayFrames.CollectionChanged -= OnDisplayFramesChanged;
        _viewModel.DisplayFrames.CollectionChanged += OnDisplayFramesChanged;
        if (_viewModel.AutoScroll)
        {
            ScheduleScrollToEnd();
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _viewModel.DisplayFrames.CollectionChanged -= OnDisplayFramesChanged;
    }

    private void OnDisplayFramesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_viewModel.AutoScroll)
        {
            ScheduleScrollToEnd();
        }
    }

    private void FrameList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FrameList.SelectedItem is EcatFrameRecord frame && !ReferenceEquals(_viewModel.SelectedFrame, frame))
        {
            _viewModel.SelectedFrame = frame;
        }
    }

    private void ScheduleScrollToEnd()
    {
        if (_scrollPending)
        {
            return;
        }

        _scrollPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            _scrollPending = false;
            if (FrameList.Items.Count > 0)
            {
                FrameList.ScrollIntoView(FrameList.Items[FrameList.Items.Count - 1]);
            }
        }));
    }
}