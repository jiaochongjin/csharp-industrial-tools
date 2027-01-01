using System.Collections.Specialized;
using System.Windows.Controls;
using NetPortDebug.ViewModels;

namespace NetPortDebug.Views.Pages;

public partial class HttpWebSocketPage : Page
{
    private readonly DataGrid _messagesGrid;

    public HttpWebSocketPage(HttpWebSocketViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        _messagesGrid = (DataGrid)FindName("WsMessagesGrid")!;
        viewModel.WsMessages.CollectionChanged += OnMessagesChanged;
    }

    private void OnMessagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && _messagesGrid.Items.Count > 0)
        {
            _messagesGrid.ScrollIntoView(_messagesGrid.Items[^1]);
        }
    }
}
