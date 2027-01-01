using System.Collections.Specialized;
using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages.Sessions;

public partial class MqttSessionView : UserControl
{
    private MqttViewModel? _viewModel;

    public MqttSessionView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) => Attach(e.NewValue as MqttViewModel);
        Loaded += (_, _) => Attach(DataContext as MqttViewModel);
    }

    private void Attach(MqttViewModel? viewModel)
    {
        if (ReferenceEquals(_viewModel, viewModel))
        {
            return;
        }

        if (_viewModel is not null)
        {
            _viewModel.FilteredRecords.CollectionChanged -= OnRecordsChanged;
        }

        _viewModel = viewModel;
        if (_viewModel is not null)
        {
            _viewModel.FilteredRecords.CollectionChanged += OnRecordsChanged;
        }
    }

    private void OnRecordsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && RecordsGrid.Items.Count > 0)
        {
            RecordsGrid.ScrollIntoView(RecordsGrid.Items[^1]);
        }
    }
}