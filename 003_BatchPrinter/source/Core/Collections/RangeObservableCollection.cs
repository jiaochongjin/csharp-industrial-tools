using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace BatchPrinter.Core.Collections;

/// <summary>支持整体替换并只触发一次 Reset 的 ObservableCollection，避免大批量日志/文档逐条刷新界面。</summary>
public sealed class RangeObservableCollection<T> : ObservableCollection<T>
{
    public void ReplaceAll(IEnumerable<T> items)
    {
        Items.Clear();
        foreach (T item in items)
        {
            Items.Add(item);
        }

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}