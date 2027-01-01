using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Models;
using NetPortDebug.Services.Protocols.OpcUa;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>OPC UA 客户端调试页：连接管理、地址空间懒加载浏览、节点读写与订阅监视。</summary>
public sealed partial class OpcUaViewModel : ProtocolViewModelBase
{
    private const int MaxMonitoredItems = 200;

    private readonly IOpcUaService _adapter;

    public OpcUaViewModel(IAppLogService log, IFrameLogService frames, IOpcUaService opcUaService)
        : base("OPC UA", log, frames)
    {
        _adapter = opcUaService;
        Policies = new[]
        {
            new OptionItem<string>("None", OpcUaPolicyUris.None),
            new OptionItem<string>("Basic128Rsa15", OpcUaPolicyUris.Basic128Rsa15),
            new OptionItem<string>("Basic256", OpcUaPolicyUris.Basic256),
            new OptionItem<string>("Basic256Sha256", OpcUaPolicyUris.Basic256Sha256),
            new OptionItem<string>("Aes128_Sha256_RsaOaep", OpcUaPolicyUris.Aes128Sha256RsaOaep),
            new OptionItem<string>("Aes256_Sha256_RsaPss", OpcUaPolicyUris.Aes256Sha256RsaPss)
        };
        Modes = new[]
        {
            new OptionItem<string>("None", "None"),
            new OptionItem<string>("Sign", "Sign"),
            new OptionItem<string>("SignAndEncrypt", "SignAndEncrypt")
        };
        AuthOptions = new[]
        {
            new OptionItem<string>("匿名", "Anonymous"),
            new OptionItem<string>("用户名密码", "UserName")
        };
        PageModes = new[]
        {
            new OptionItem<string>("浏览读写", "Browse"),
            new OptionItem<string>("订阅监视", "Subscribe")
        };

        _selectedPolicy = Policies[0];
        _selectedMode = Modes[0];
        _selectedAuth = AuthOptions[0];
        _selectedPageMode = PageModes[0];
    }

    // ===== 连接参数 =====

    public IReadOnlyList<OptionItem<string>> Policies { get; }

    public IReadOnlyList<OptionItem<string>> Modes { get; }

    public IReadOnlyList<OptionItem<string>> AuthOptions { get; }

    public IReadOnlyList<OptionItem<string>> PageModes { get; }

    [ObservableProperty]
    private string _endpointUrl = "opc.tcp://127.0.0.1:4840";

    [ObservableProperty]
    private OptionItem<string> _selectedPolicy;

    [ObservableProperty]
    private OptionItem<string> _selectedMode;

    [ObservableProperty]
    private OptionItem<string> _selectedAuth;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _timeoutText = "15000";

    public ObservableCollection<OpcUaEndpointSummary> DiscoveredEndpoints { get; } = new();

    [ObservableProperty]
    private OpcUaEndpointSummary? _selectedEndpoint;

    public bool IsUserNameAuth => SelectedAuth.Value == "UserName";

    public bool IsUserNameCredentialsEnabled => IsUserNameAuth && CanEditParameters;

    partial void OnSelectedAuthChanged(OptionItem<string> value)
    {
        OnPropertyChanged(nameof(IsUserNameAuth));
        OnPropertyChanged(nameof(IsUserNameCredentialsEnabled));
    }

    partial void OnSelectedEndpointChanged(OpcUaEndpointSummary? value)
    {
        if (value is null)
        {
            return;
        }

        SelectedPolicy = Policies.FirstOrDefault(p => p.Value == value.SecurityPolicyUri) ?? Policies[0];
        SelectedMode = Modes.FirstOrDefault(m => m.Value == value.SecurityModeText) ?? Modes[0];
    }

    // ===== 地址空间浏览 =====

    public ObservableCollection<UaNodeItem> RootNodes { get; } = new();

    [ObservableProperty]
    private UaNodeItem? _selectedNode;

    // ===== 节点读写 =====

    [ObservableProperty]
    private string _readValueText = string.Empty;

    [ObservableProperty]
    private string _readDataTypeText = string.Empty;

    [ObservableProperty]
    private string _readTimestampText = string.Empty;

    [ObservableProperty]
    private string _readStatusText = string.Empty;

    [ObservableProperty]
    private bool _readIsGood;

    [ObservableProperty]
    private string _writeText = string.Empty;

    [ObservableProperty]
    private string _writeResultText = string.Empty;

    // ===== 订阅监视 =====

    public ObservableCollection<UaMonitoredRow> MonitorItems { get; } = new();

    [ObservableProperty]
    private UaMonitoredRow? _selectedMonitorItem;

    [ObservableProperty]
    private string _newNodeIdText = string.Empty;

    [ObservableProperty]
    private string _newSamplingText = "500";

    [ObservableProperty]
    private string _newPublishingText = "1000";

    [ObservableProperty]
    private OptionItem<string> _selectedPageMode;

    public bool IsBrowseMode => SelectedPageMode.Value == "Browse";

    public bool IsSubscribeMode => SelectedPageMode.Value == "Subscribe";

    partial void OnSelectedPageModeChanged(OptionItem<string> value)
    {
        OnPropertyChanged(nameof(IsBrowseMode));
        OnPropertyChanged(nameof(IsSubscribeMode));
    }

    private bool CanDiscover => !IsBusy && CanEditParameters;

    private bool CanReadWrite => IsConnected && SelectedNode is not null;

    private bool CanAddMonitor => IsConnected;

    private bool CanRemoveMonitor => IsConnected && SelectedMonitorItem is not null;

    // ===== 连接生命周期 =====

    protected override async Task ConnectCoreAsync()
    {
        if (!int.TryParse(TimeoutText.Trim(), out int timeout) || timeout < 50)
        {
            throw new InvalidOperationException("超时时间必须是不小于 50 ms 的整数。");
        }

        var options = new OpcUaConnectOptions
        {
            EndpointUrl = EndpointUrl.Trim(),
            SecurityPolicyUri = SelectedPolicy.Value,
            SecurityModeText = SelectedMode.Value,
            IsUserNameAuth = IsUserNameAuth,
            Username = Username.Trim(),
            Password = Password,
            TimeoutMs = timeout,
            EndpointIndex = SelectedEndpoint?.Index ?? -1
        };

        _adapter.ConnectionLost += OnAdapterConnectionLost;
        await _adapter.ConnectAsync(options, CancellationToken.None).ConfigureAwait(false);
        UpdateStatusMessage($"已连接 {_adapter.RemoteEndpoint}");
        Frames.AddInfo("OPC UA", _adapter.RemoteEndpoint,
            $"连接成功（{SelectedPolicy.DisplayName} / {SelectedMode.DisplayName} / {(IsUserNameAuth ? "用户名密码" : "匿名")}）");

        RunOnUi(BuildRootNodes);
    }

    protected override async Task DisconnectCoreAsync()
    {
        await ClearMonitorsAsync().ConfigureAwait(false);
        await _adapter.DisconnectAsync(CancellationToken.None).ConfigureAwait(false);
        RunOnUi(() =>
        {
            MonitorItems.Clear();
            RootNodes.Clear();
            ClearReadPanel();
        });
    }

    protected override void DisposeCore()
    {
        _adapter.ConnectionLost -= OnAdapterConnectionLost;
        _adapter.Dispose();
    }

    protected override void RefreshCommandStates()
    {
        if (!IsOnUiThread)
        {
            RunOnUi(RefreshCommandStates);
            return;
        }

        base.RefreshCommandStates();
        OnPropertyChanged(nameof(IsUserNameCredentialsEnabled));
        DiscoverEndpointsCommand.NotifyCanExecuteChanged();
        ReadCommand.NotifyCanExecuteChanged();
        WriteCommand.NotifyCanExecuteChanged();
        AddMonitorCommand.NotifyCanExecuteChanged();
        RemoveMonitorCommand.NotifyCanExecuteChanged();
        ClearMonitorsCommand.NotifyCanExecuteChanged();
    }

    // ===== 端点发现 =====

    [RelayCommand(CanExecute = nameof(CanDiscover))]
    private async Task DiscoverEndpointsAsync()
    {
        if (!int.TryParse(TimeoutText.Trim(), out int timeout) || timeout < 50)
        {
            timeout = 15000;
        }

        try
        {
            IReadOnlyList<OpcUaEndpointSummary> endpoints = await _adapter
                .DiscoverEndpointsAsync(EndpointUrl, timeout, CancellationToken.None)
                .ConfigureAwait(false);
            RunOnUi(() =>
            {
                DiscoveredEndpoints.Clear();
                foreach (OpcUaEndpointSummary endpoint in endpoints)
                {
                    DiscoveredEndpoints.Add(endpoint);
                }

                SelectedEndpoint = DiscoveredEndpoints.FirstOrDefault();
            });
            Info($"发现 {endpoints.Count} 个端点");
            Frames.AddInfo("OPC UA", EndpointUrl.Trim(), $"发现 {endpoints.Count} 个端点");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            Error($"发现端点失败：{msg}");
            Frames.AddInfo("OPC UA", EndpointUrl.Trim(), $"发现端点失败：{msg}", isError: true);
        }
    }

    // ===== 地址空间懒加载 =====

    private void BuildRootNodes()
    {
        RootNodes.Clear();
        RootNodes.Add(CreateNode("Objects", "i=85", "Object"));
        RootNodes.Add(CreateNode("Views", "i=87", "View"));
    }

    private UaNodeItem CreateNode(string displayName, string nodeIdText, string nodeClassText)
    {
        var node = new UaNodeItem(displayName, nodeIdText, nodeClassText)
        {
            HasChildren = true
        };
        node.IsExpandedChanged += OnNodeExpandedChanged;
        node.Children.Add(UaNodeItem.CreatePlaceholder());
        return node;
    }

    private async void OnNodeExpandedChanged(UaNodeItem node)
    {
        if (!node.IsExpanded || node.IsLoading || node.IsLoaded)
        {
            return;
        }

        await LoadChildrenAsync(node).ConfigureAwait(false);
    }

    private async Task LoadChildrenAsync(UaNodeItem node)
    {
        node.IsLoading = true;
        try
        {
            IReadOnlyList<OpcUaBrowseNode> children = await _adapter
                .BrowseChildrenAsync(node.NodeIdText, CancellationToken.None)
                .ConfigureAwait(false);
            RunOnUi(() =>
            {
                node.Children.Clear();
                foreach (OpcUaBrowseNode child in children)
                {
                    var item = new UaNodeItem(child.DisplayName, child.NodeIdText, child.NodeClassText)
                    {
                        HasChildren = child.HasChildren
                    };
                    if (child.HasChildren)
                    {
                        item.IsExpandedChanged += OnNodeExpandedChanged;
                        item.Children.Add(UaNodeItem.CreatePlaceholder());
                    }

                    node.Children.Add(item);
                }

                node.IsLoaded = true;
                node.HasChildren = children.Count > 0;
            });
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            RunOnUi(() => node.Children.Clear());
            Warn($"浏览 {node.NodeIdText} 失败：{msg}");
        }
        finally
        {
            RunOnUi(() => node.IsLoading = false);
        }
    }

    // ===== 节点读写 =====

    [RelayCommand(CanExecute = nameof(CanReadWrite))]
    private async Task ReadAsync()
    {
        if (SelectedNode is not { } node)
        {
            return;
        }

        try
        {
            OpcUaReadResult result = await _adapter.ReadAsync(node.NodeIdText, CancellationToken.None).ConfigureAwait(false);
            RunOnUi(() => ApplyRead(result));
            Info($"读取 {node.NodeIdText} = {result.ValueText}");
            Frames.AddInfo("OPC UA", _adapter.RemoteEndpoint, $"读取 {node.NodeIdText} = {result.ValueText}");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            RunOnUi(ClearReadPanel);
            Error($"读取 {node.NodeIdText} 失败：{msg}");
            Frames.AddInfo("OPC UA", _adapter.RemoteEndpoint, $"读取失败 {node.NodeIdText}：{msg}", isError: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanReadWrite))]
    private async Task WriteAsync()
    {
        if (SelectedNode is not { } node)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(WriteText))
        {
            Warn("请输入要写入的值。");
            return;
        }

        try
        {
            OpcUaWriteResult result = await _adapter
                .WriteAsync(node.NodeIdText, WriteText, CancellationToken.None)
                .ConfigureAwait(false);
            RunOnUi(() => WriteResultText = result.Message);
            if (!result.Success)
            {
                Error($"写入 {node.NodeIdText} 失败：{result.Message}");
                Frames.AddInfo("OPC UA", _adapter.RemoteEndpoint, $"写入失败 {node.NodeIdText}：{result.Message}", isError: true);
                return;
            }

            Info($"写入 {node.NodeIdText} = {WriteText.Trim()}");
            Frames.AddInfo("OPC UA", _adapter.RemoteEndpoint, $"写入 {node.NodeIdText} = {WriteText.Trim()}");

            OpcUaReadResult read = await _adapter.ReadAsync(node.NodeIdText, CancellationToken.None).ConfigureAwait(false);
            RunOnUi(() => ApplyRead(read));
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            RunOnUi(() => WriteResultText = msg);
            Error($"写入 {node.NodeIdText} 失败：{msg}");
            Frames.AddInfo("OPC UA", _adapter.RemoteEndpoint, $"写入失败 {node.NodeIdText}：{msg}", isError: true);
        }
    }

    private void ApplyRead(OpcUaReadResult result)
    {
        ReadValueText = result.ValueText;
        ReadDataTypeText = result.DataTypeText;
        ReadTimestampText = result.SourceTimestampText;
        ReadStatusText = result.StatusCodeText;
        ReadIsGood = result.IsGood;
    }

    private void ClearReadPanel()
    {
        ReadValueText = string.Empty;
        ReadDataTypeText = string.Empty;
        ReadTimestampText = string.Empty;
        ReadStatusText = string.Empty;
        ReadIsGood = false;
        WriteResultText = string.Empty;
    }

    // ===== 订阅监视 =====

    [RelayCommand(CanExecute = nameof(CanAddMonitor))]
    private async Task AddMonitorAsync()
    {
        string nodeId = NewNodeIdText.Trim();
        if (string.IsNullOrWhiteSpace(nodeId))
        {
            Warn("请输入要监视的节点 NodeId。");
            return;
        }

        if (!int.TryParse(NewSamplingText.Trim(), out int sampling) || sampling < 50)
        {
            Warn("采样间隔必须是不小于 50 ms 的整数。");
            return;
        }

        if (!int.TryParse(NewPublishingText.Trim(), out int publishing) || publishing < 100)
        {
            Warn("发布间隔必须是不小于 100 ms 的整数。");
            return;
        }

        if (MonitorItems.Count >= MaxMonitoredItems)
        {
            Warn($"监视项最多 {MaxMonitoredItems} 条。");
            return;
        }

        var row = new UaMonitoredRow(nodeId, sampling, publishing);
        try
        {
            OpcUaMonitoredHandle handle = await _adapter
                .SubscribeAsync(nodeId, sampling, publishing, update => RunOnUi(() => row.ApplyUpdate(update)), CancellationToken.None)
                .ConfigureAwait(false);
            row.Attach(handle);
            RunOnUi(() => MonitorItems.Add(row));
            Info($"开始监视 {nodeId}");
            Frames.AddInfo("OPC UA", _adapter.RemoteEndpoint,
                $"订阅监视 {nodeId}（采样 {sampling} ms / 发布 {publishing} ms）");
            NewNodeIdText = string.Empty;
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            Error($"添加监视项失败：{msg}");
            Frames.AddInfo("OPC UA", _adapter.RemoteEndpoint, $"订阅失败 {nodeId}：{msg}", isError: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanRemoveMonitor))]
    private async Task RemoveMonitorAsync()
    {
        if (SelectedMonitorItem is not { } row)
        {
            return;
        }

        await RemoveRowAsync(row).ConfigureAwait(false);
    }

    [RelayCommand(CanExecute = nameof(CanAddMonitor))]
    private async Task ClearMonitorsAsync()
    {
        foreach (UaMonitoredRow row in MonitorItems.ToList())
        {
            await RemoveRowAsync(row).ConfigureAwait(false);
        }
    }

    private async Task RemoveRowAsync(UaMonitoredRow row)
    {
        try
        {
            if (row.Handle is not null)
            {
                await _adapter.UnsubscribeAsync(row.Handle, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            Warn($"取消监视 {row.NodeIdText} 失败：{DescribeError(ex)}");
        }
        finally
        {
            RunOnUi(() => MonitorItems.Remove(row));
        }
    }

    private void OnAdapterConnectionLost(object? sender, EventArgs e)
    {
        RunOnUi(() =>
        {
            _ = ClearMonitorsAsync();
            RootNodes.Clear();
            ClearReadPanel();
            SetState(ConnectionState.Disconnected, "连接已断开");
            Warn("与 OPC UA 服务器的连接已断开。");
        });
    }
}

/// <summary>地址空间树节点模型。</summary>
public sealed partial class UaNodeItem : ObservableObject
{
    public UaNodeItem(string displayName, string nodeIdText, string nodeClassText)
    {
        DisplayName = displayName;
        NodeIdText = nodeIdText;
        NodeClassText = nodeClassText;
    }

    /// <summary>懒加载占位节点（每次返回新实例，避免同一视觉元素挂到多棵子树）。</summary>
    public static UaNodeItem CreatePlaceholder() => new("加载中…", string.Empty, string.Empty);

    public string DisplayName { get; }

    public string NodeIdText { get; }

    public string NodeClassText { get; }

    public ObservableCollection<UaNodeItem> Children { get; } = new();

    [ObservableProperty]
    private bool _hasChildren;

    [ObservableProperty]
    private bool _isLoaded;

    [ObservableProperty]
    private bool _isLoading;

    private bool _isExpanded;

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (SetProperty(ref _isExpanded, value) && value)
            {
                IsExpandedChanged?.Invoke(this);
            }
        }
    }

    public event Action<UaNodeItem>? IsExpandedChanged;
}

/// <summary>监视表行模型。</summary>
public sealed partial class UaMonitoredRow : ObservableObject
{
    public UaMonitoredRow(string nodeIdText, int sampling, int publishing)
    {
        NodeIdText = nodeIdText;
        SamplingText = sampling.ToString();
        PublishingText = publishing.ToString();
    }

    public string NodeIdText { get; }

    public string SamplingText { get; }

    public string PublishingText { get; }

    [ObservableProperty]
    private string _currentValue = string.Empty;

    [ObservableProperty]
    private string _timestampText = string.Empty;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private bool _isGood;

    internal OpcUaMonitoredHandle? Handle { get; private set; }

    public void Attach(OpcUaMonitoredHandle handle) => Handle = handle;

    public void ApplyUpdate(OpcUaMonitoredUpdate update)
    {
        CurrentValue = update.ValueText;
        TimestampText = update.TimestampText;
        StatusText = update.StatusCodeText;
        IsGood = update.IsGood;
    }
}
