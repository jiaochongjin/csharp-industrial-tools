using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NetPortDebug.ViewModels;

/// <summary>会话标签的非泛型视图接口：供标签栏交互（切换 / 就地重命名 / 删除）。</summary>
public interface ISessionItemView
{
    bool IsEditing { get; }

    void Select();

    void BeginEdit();

    void CommitEdit();

    void CancelEdit();
}

/// <summary>一个独立的调试会话实例：拥有独立的连接参数、状态、收发记录与实例标识。</summary>
public sealed partial class SessionItem<TVm> : ObservableObject, ISessionItemView where TVm : ProtocolViewModelBase
{
    private readonly Action<SessionItem<TVm>> _select;
    private readonly Action<SessionItem<TVm>> _close;
    private readonly Action _add;
    private string _titleBeforeEdit = string.Empty;

    public SessionItem(string instanceTag, string title, TVm viewModel, Action<SessionItem<TVm>> select, Action<SessionItem<TVm>> close, Action? add = null)
    {
        InstanceTag = instanceTag;
        _title = title;
        _titleBeforeEdit = title;
        ViewModel = viewModel;
        _select = select;
        _close = close;
        _add = add ?? (() => { });
    }

    /// <summary>实例标识（协议前缀 + 序号，例如 M1、G2），用于日志与抓包区分。</summary>
    public string InstanceTag { get; }

    /// <summary>会话标题（可在标签右键“重命名”中就地修改）。</summary>
    [ObservableProperty]
    private string _title;

    public TVm ViewModel { get; }

    [ObservableProperty]
    private bool _isActive;

    /// <summary>是否处于就地重命名编辑状态（控制标题文本框显隐，默认隐藏）。</summary>
    [ObservableProperty]
    private bool _isEditing;

    /// <summary>右键菜单「重命名」：进入就地编辑状态。</summary>
    [RelayCommand]
    private void Rename()
    {
        _titleBeforeEdit = Title;
        IsEditing = true;
    }

    /// <summary>右键菜单「新增」：为同一协议新建一个会话实例并切换过去。</summary>
    [RelayCommand]
    private void Add() => _add();

    /// <summary>右键菜单「删除」：仅当存在多个会话时可用（仅剩 1 个时禁用并提示至少保留一个会话）。</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    [NotifyPropertyChangedFor(nameof(DeleteToolTip))]
    private bool _canDelete;

    /// <summary>右键菜单「删除」的提示文字：仅剩 1 个会话时提示至少保留一个会话。</summary>
    public string DeleteToolTip => CanDelete ? "关闭并释放该会话的连接" : "至少保留一个会话";

    /// <summary>右键菜单「删除」：仅当存在多个会话时可用；关闭并释放连接后切换到剩余会话。</summary>
    [RelayCommand(CanExecute = nameof(CanDelete))]
    private void Delete()
    {
        if (!CanDelete)
        {
            return;
        }

        _close(this);
    }

    /// <summary>点击标签切换为当前会话。</summary>
    public void Select() => _select(this);

    public void BeginEdit()
    {
        _titleBeforeEdit = Title;
        IsEditing = true;
    }

    /// <summary>结束编辑：名称为空则恢复原名，编辑完成后隐藏输入框。</summary>
    public void CommitEdit()
    {
        string trimmed = (Title ?? string.Empty).Trim();
        Title = trimmed.Length == 0 ? _titleBeforeEdit : trimmed;
        IsEditing = false;
    }

    /// <summary>取消编辑：恢复原名并隐藏输入框。</summary>
    public void CancelEdit()
    {
        Title = _titleBeforeEdit;
        IsEditing = false;
    }
}

/// <summary>会话描述：供左侧导航栏列出某协议的已有实例。</summary>
public sealed record SessionDescriptor(string Tag, string Title, bool IsActive);

/// <summary>多会话宿主的非泛型接口：供导航栏右键“新建实例 / 切换实例”跨页面调用。</summary>
public interface ISessionHost
{
    string ProtocolTitle { get; }

    IReadOnlyList<SessionDescriptor> DescribeSessions();

    /// <summary>新建一个实例并切换为当前激活会话。</summary>
    void CreateAndActivate();

    /// <summary>按实例标识切换到指定会话。</summary>
    bool ActivateByTag(string instanceTag);
}

/// <summary>
/// 协议页多会话宿主：同一协议页可同时存在多个互不干扰的调试实例（新建 / 关闭 / 切换 / 重命名）。
/// </summary>
public abstract partial class SessionHostViewModel<TVm> : ObservableObject, IDisposable, ISessionHost where TVm : ProtocolViewModelBase
{
    private readonly Func<string, TVm> _factory;
    private readonly string _tagPrefix;
    private readonly string _titlePrefix;
    private int _seq;
    private bool _disposed;

    protected SessionHostViewModel(Func<string, TVm> factory, string tagPrefix, string titlePrefix = "会话", string protocolTitle = "")
    {
        _factory = factory;
        _tagPrefix = tagPrefix;
        _titlePrefix = titlePrefix;
        ProtocolTitle = string.IsNullOrEmpty(protocolTitle) ? tagPrefix : protocolTitle;
        AddSession();
    }

    public string ProtocolTitle { get; }

    public IReadOnlyList<SessionDescriptor> DescribeSessions()
        => Sessions.Select(s => new SessionDescriptor(s.InstanceTag, s.Title, s.IsActive)).ToList();

    public void CreateAndActivate() => AddSession();

    public bool ActivateByTag(string instanceTag)
    {
        SessionItem<TVm>? item = Sessions.FirstOrDefault(s => string.Equals(s.InstanceTag, instanceTag, StringComparison.OrdinalIgnoreCase));
        if (item is null)
        {
            return false;
        }

        ActiveSession = item;
        return true;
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
        var item = new SessionItem<TVm>(tag, $"{_titlePrefix} {_seq}", vm, SelectSessionItem, CloseSession, AddSession);
        Sessions.Add(item);
        OnPropertyChanged(nameof(SessionCount));
        UpdateCloseStates();
        ActiveSession = item;
    }

    /// <summary>仅当存在 2 个及以上会话时才允许关闭/删除（始终至少保留当前这一个会话，关掉最后一个不自动新建）。</summary>
    private void UpdateCloseStates()
    {
        bool canClose = Sessions.Count > 1;
        foreach (SessionItem<TVm> session in Sessions)
        {
            session.CanDelete = canClose;
        }
    }

    private void SelectSessionItem(SessionItem<TVm> item) => ActiveSession = item;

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

        // 始终至少保留一个会话：仅剩 1 个时忽略关闭请求，不新建会话。
        if (Sessions.Count <= 1)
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
        UpdateCloseStates();
        if (ReferenceEquals(ActiveSession, item) && Sessions.Count > 0)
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
