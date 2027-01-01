using System.Collections.Specialized;
using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class GenericDebugPage : Page
{
    public GenericDebugPage(GenericDebugViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.Transcript.CollectionChanged += OnTranscriptChanged;
    }

    private void OnTranscriptChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && TranscriptList.Items.Count > 0)
        {
            TranscriptList.ScrollIntoView(TranscriptList.Items[^1]);
        }
    }
}
