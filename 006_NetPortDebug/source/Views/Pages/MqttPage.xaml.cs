using System.Collections.Specialized;
using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class MqttPage : Page
{
    public MqttPage(MqttViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.FilteredRecords.CollectionChanged += OnRecordsChanged;
    }

    private void OnRecordsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && RecordsGrid.Items.Count > 0)
        {
            RecordsGrid.ScrollIntoView(RecordsGrid.Items[^1]);
        }
    }
}
