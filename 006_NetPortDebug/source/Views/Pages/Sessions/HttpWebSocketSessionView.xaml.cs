using System.Collections.Specialized;
using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages.Sessions;

public partial class HttpWebSocketSessionView : UserControl
{
    private readonly DataGrid _messagesGrid;
    private HttpWebSocketViewModel? _viewModel;

    public HttpWebSocketSessionView()
    {
        InitializeComponent();
        _messagesGrid = (DataGrid)FindName("WsMessagesGrid")!;
        DataContextChanged += (_, e) => Attach(e.NewValue as HttpWebSocketViewModel);
        Loaded += (_, _) => Attach(DataContext as HttpWebSocketViewModel);
    }

    private void Attach(HttpWebSocketViewModel? viewModel)
    {
        if (ReferenceEquals(_viewModel, viewModel))
        {
            return;
        }

        if (_viewModel is not null)
        {
            _viewModel.WsMessages.CollectionChanged -= OnMessagesChanged;
        }

        _viewModel = viewModel;
        if (_viewModel is not null)
        {
            _viewModel.WsMessages.CollectionChanged += OnMessagesChanged;
        }
    }

    private void OnMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && _messagesGrid.Items.Count > 0)
        {
            _messagesGrid.ScrollIntoView(_messagesGrid.Items[^1]);
        }
    }
}