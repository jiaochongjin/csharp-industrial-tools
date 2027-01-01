using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NetPortDebug.ViewModels;

/// <summary>一个独立的调试会话实例：拥有独立的连接参数、状态、收发记录与实例标识。</summary>
public sealed partial class SessionItem<TVm> : ObservableObject where TVm : ProtocolViewModelBase
{
    public SessionItem(string instanceTag, string title, TVm viewModel)
    {
        InstanceTag = instanceTag;
        _title = title;
        ViewModel = viewModel;
    }

    /// <summary>实例标识（协议前缀 + 序号，例如 M1、G2），用于日志与抓包区分。</summary>
    public string InstanceTag { get; }

    /// <summary>可重命名的会话标题。</summary>
    [ObservableProperty]
    private string _title;

    public TVm ViewModel { get; }

    [ObservableProperty]
    private bool _isActive;
}

/// <summary>
/// 协议页多会话宿主：同一协议页可同时存在多个互不干扰的调试实例（新建 / 关闭 / 切换 / 重命名）。
/// </summary>
public abstract partial class SessionHostViewModel<TVm> : ObservableObject, IDisposable where TVm : ProtocolViewModelBase
{
    private readonly Func<string, TVm> _factory;
    private readonly string _tagPrefix;
    private readonly string _titlePrefix;
    private int _seq;
    private bool _disposed;

    protected SessionHostViewModel(Func<string, TVm> factory, string tagPrefix, string titlePrefix = "会话")
    {
        _factory = factory;
        _tagPrefix = tagPrefix;
        _titlePrefix = titlePrefix;
        AddSession();
    }

    public ObservableCollection<SessionItem<TVm>> Sessions { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveViewModel))]
    private SessionItem<TVm>? _activeSession;

    public TVm? ActiveViewModel => ActiveSession?.ViewModel;

    public int SessionCount => Sessions.Count;

    partial void OnActiveSessionChanged(SessionItem<TVm>? oldValue, SessionItem<TVm>? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsActive = false;
        }

        if (newValue is not null)
        {
            newValue.IsActive = true;
        }
    }

    [RelayCommand]
    private void AddSession()
    {
        _seq++;
        string tag = _tagPrefix + _seq.ToString(CultureInfo.InvariantCulture);
        TVm vm = _factory(tag);
        var item = new SessionItem<TVm>(tag, $"{_titlePrefix} {_seq}", vm);
        Sessions.Add(item);
        OnPropertyChanged(nameof(SessionCount));
        ActiveSession = item;
    }

    [RelayCommand]
    private void SelectSession(SessionItem<TVm>? item)
    {
        if (item is not null)
        {
            ActiveSession = item;
        }
    }

    [RelayCommand]
    private void CloseSession(SessionItem<TVm>? item)
    {
        if (item is null)
        {
            return;
        }

        int index = Sessions.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        try
        {
            item.ViewModel.Dispose();
        }
        catch
        {
            // 关闭清理异常忽略
        }

        Sessions.RemoveAt(index);
        OnPropertyChanged(nameof(SessionCount));
        if (Sessions.Count == 0)
        {
            AddSession();
            return;
        }

        if (ReferenceEquals(ActiveSession, item))
        {
            ActiveSession = Sessions[Math.Min(index, Sessions.Count - 1)];
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (SessionItem<TVm> session in Sessions.ToList())
        {
            try
            {
                session.ViewModel.Dispose();
            }
            catch
            {
                // 退出清理异常忽略
            }
        }

        Sessions.Clear();
        GC.SuppressFinalize(this);
    }
}
