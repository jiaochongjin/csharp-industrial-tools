using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages.Sessions;

public partial class GenericDebugSessionView : UserControl
{
    private GenericDebugViewModel? _viewModel;

    public GenericDebugSessionView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) => Attach(e.NewValue as GenericDebugViewModel);
        Loaded += (_, _) => Attach(DataContext as GenericDebugViewModel);
    }

    private void Attach(GenericDebugViewModel? viewModel)
    {
        if (ReferenceEquals(_viewModel, viewModel))
        {
            return;
        }

        if (_viewModel is not null)
        {
            _viewModel.Transcript.CollectionChanged -= OnTranscriptChanged;
        }

        _viewModel = viewModel;
        if (_viewModel is not null)
        {
            _viewModel.Transcript.CollectionChanged += OnTranscriptChanged;
        }
    }

    private void OnTranscriptChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && TranscriptList.Items.Count > 0)
        {
            TranscriptList.ScrollIntoView(TranscriptList.Items[^1]);
        }
    }

    private void OnSendToClientClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is ServerClientRow row && DataContext is GenericDebugViewModel viewModel)
        {
            viewModel.SendToClientCommand.Execute(row);
            SendInputBox.Focus();
            SendInputBox.BringIntoView();
        }
    }
}