using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Models;
using NetPortDebug.Services.Protocols.Bacnet;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>BACnet/IP 调试页：本地网卡绑定、Who-Is 设备发现、对象属性读写。</summary>
public sealed partial class BacnetViewModel : ProtocolViewModelBase
{
    private const int DefaultPort = 47808;
    private const int DefaultTimeoutMs = 3000;
    private const int MinTimeoutMs = 500;
    private const int MaxTimeoutMs = 60000;

    private readonly IBacnetService _adapter;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CancellationTokenSource? _discoverCts;
    private bool _discovering;

    public BacnetViewModel(IAppLogService log, IFrameLogService frames, IBacnetService bacnetService)
        : base("BACnet/IP", log, frames)
    {
        _adapter = bacnetService;
        LocalIpOptions = EnumerateLocalAddresses();
        _selectedLocalIp = LocalIpOptions.FirstOrDefault(o => !o.Value.Contains("127.0.0.1", StringComparison.Ordinal))
                           ?? LocalIpOptions[0];

        ObjectTypeOptions = _adapter.ObjectTypeOptions;
        PropertyOptions = _adapter.PropertyOptions;
        _selectedObjectType = ObjectTypeOptions[0];
        _selectedProperty = PropertyOptions[0];
    }

    // ===== 连接参数 =====

    public IReadOnlyList<OptionItem<string>> LocalIpOptions { get; }

    public IReadOnlyList<BacnetNamedOption> ObjectTypeOptions { get; }

    public IReadOnlyList<BacnetNamedOption> PropertyOptions { get; }

    [ObservableProperty]
    private OptionItem<string> _selectedLocalIp;

    [ObservableProperty]
    private string _portText = DefaultPort.ToString(CultureInfo.InvariantCulture);

    [ObservableProperty]
    private string _timeoutText = DefaultTimeoutMs.ToString(CultureInfo.InvariantCulture);

    // ===== 设备发现 =====

    public ObservableCollection<BacnetDeviceInfo> Devices { get; } = new();

    [ObservableProperty]
    private BacnetDeviceInfo? _selectedDevice;

    [ObservableProperty]
    private string _lowLimitText = string.Empty;

    [ObservableProperty]
    private string _highLimitText = string.Empty;

    [ObservableProperty]
    private bool _isDiscovering;

    [ObservableProperty]
    private string _discoveryStatusText = string.Empty;

    // ===== 属性读写 =====

    [ObservableProperty]
    private BacnetNamedOption _selectedObjectType;

    [ObservableProperty]
    private BacnetNamedOption _selectedProperty;

    [ObservableProperty]
    private string _instanceText = "0";

    [ObservableProperty]
    private string _customPropertyText = string.Empty;

    [ObservableProperty]
    private string _writeValueText = string.Empty;

    [ObservableProperty]
    private string _readValueText = string.Empty;

    [ObservableProperty]
    private string _readTypeText = string.Empty;

    [ObservableProperty]
    private string _readStatusText = string.Empty;

    [ObservableProperty]
    private string _ioErrorText = string.Empty;

    /// <summary>当前选中设备的地址文本（界面展示）。</summary>
    public string SelectedDeviceText => SelectedDevice is null
        ? "未选择设备"
        : $"#{SelectedDevice.DeviceId}  {SelectedDevice.AddressText}";

    private bool CanDiscover => IsConnected && !_discovering;

    private bool CanIo => IsConnected;

    partial void OnSelectedDeviceChanged(BacnetDeviceInfo? value)
    {
        OnPropertyChanged(nameof(SelectedDeviceText));
    }

    protected override void RefreshCommandStates()
    {
        if (!IsOnUiThread)
        {
            RunOnUi(RefreshCommandStates);
            return;
        }

        base.RefreshCommandStates();
        DiscoverCommand.NotifyCanExecuteChanged();
        ReadCommand.NotifyCanExecuteChanged();
        WriteCommand.NotifyCanExecuteChanged();
    }

    protected override async Task ConnectCoreAsync()
    {
        int port = ParsePort(PortText);
        int timeout = ParseTimeout(TimeoutText);

        await _adapter.ConnectAsync(SelectedLocalIp.Value, port, timeout, CancellationToken.None);
        SetState(ConnectionState.Connected, $"本地绑定 {SelectedLocalIp.Value}:{port}，传输层就绪");
        Frames.AddInfo(ProtocolName, SelectedLocalIp.Value, $"BACnet/IP 传输层就绪（UDP {port}）");
    }

    protected override Task DisconnectCoreAsync()
    {
        _discoverCts?.Cancel();
        _discoverCts?.Dispose();
        _discoverCts = null;
        _adapter.Disconnect();
        Devices.Clear();
        SelectedDevice = null;
        DiscoveryStatusText = string.Empty;
        ReadValueText = string.Empty;
        ReadTypeText = string.Empty;
        ReadStatusText = string.Empty;
        IoErrorText = string.Empty;
        return Task.CompletedTask;
    }

    protected override void DisposeCore()
    {
        _discoverCts?.Dispose();
        _adapter.Dispose();
        _gate.Dispose();
    }

    [RelayCommand(CanExecute = nameof(CanDiscover))]
    private async Task DiscoverAsync()
    {
        int? low = ParseOptionalLimit(LowLimitText, "起始 Device ID");
        int? high = ParseOptionalLimit(HighLimitText, "结束 Device ID");
        if (low.HasValue != high.HasValue)
        {
            Warn("Device ID 范围需同时填写起始与结束；留空则为全范围发现。");
            return;
        }

        int timeout = ParseTimeout(TimeoutText);
        _discovering = true;
        IsDiscovering = true;
        DiscoveryStatusText = "正在广播 Who-Is，等待 I-Am 响应…";
        RefreshCommandStates();

        _discoverCts = new CancellationTokenSource();
        await _gate.WaitAsync();
        try
        {
            Devices.Clear();
            IReadOnlyList<BacnetDeviceInfo> results = await _adapter.DiscoverAsync(low, high, timeout, _discoverCts.Token);
            foreach (BacnetDeviceInfo device in results)
            {
                RunOnUi(() => Devices.Add(device));
            }

            SelectedDevice = Devices.FirstOrDefault();
            DiscoveryStatusText = results.Count == 0
                ? "未收到任何 I-Am 响应：请检查网段、防火墙与设备 BACnet 端口（默认 47808）。"
                : $"发现 {results.Count} 台设备。";
            Info($"设备发现完成：{results.Count} 台。");
            Frames.AddInfo(ProtocolName, "广播", $"Who-Is 发现 {results.Count} 台设备");
        }
        catch (Exception ex)
        {
            DiscoveryStatusText = "发现失败：" + ex.Message;
            Error("设备发现失败：" + ex.Message);
            Frames.AddInfo(ProtocolName, "广播", "设备发现失败：" + ex.Message, isError: true);
        }
        finally
        {
            _gate.Release();
            _discovering = false;
            IsDiscovering = false;
            RefreshCommandStates();
        }
    }

    [RelayCommand(CanExecute = nameof(CanIo))]
    private async Task ReadAsync()
    {
        if (!TryBuildObject(out BacnetObjectRef? obj, out int propertyId, out string? error))
        {
            IoErrorText = error!;
            Warn(error!);
            return;
        }

        await RunIoAsync("读取", async ct =>
        {
            BacnetReadResult result = await _adapter.ReadAsync(SelectedDevice!, obj!, propertyId, ct);
            ReadValueText = result.ValueText;
            ReadTypeText = result.TypeText;
            ReadStatusText = result.StatusText;
            Debug($"读取 {SelectedDevice!.AddressText} {obj!.ObjectType}:{obj.Instance} 属性 {propertyId} = {result.ValueText}");
            Frames.AddInfo(ProtocolName, SelectedDevice!.AddressText,
                $"读取 {obj.ObjectType}:{obj.Instance} 属性 {propertyId} → {result.ValueText}");
        });
    }

    [RelayCommand(CanExecute = nameof(CanIo))]
    private async Task WriteAsync()
    {
        if (string.IsNullOrWhiteSpace(WriteValueText))
        {
            IoErrorText = "请输入要写入的值。";
            Warn("请输入要写入的值。");
            return;
        }

        if (!TryBuildObject(out BacnetObjectRef? obj, out int propertyId, out string? error))
        {
            IoErrorText = error!;
            Warn(error!);
            return;
        }

        string valueText = WriteValueText.Trim();
        await RunIoAsync("写入", async ct =>
        {
            await _adapter.WriteAsync(SelectedDevice!, obj!, propertyId, valueText, ct);
            Info($"写入 {SelectedDevice!.AddressText} {obj!.ObjectType}:{obj.Instance} 属性 {propertyId} = {valueText}");
            Frames.AddInfo(ProtocolName, SelectedDevice!.AddressText,
                $"写入 {obj.ObjectType}:{obj.Instance} 属性 {propertyId} = {valueText}");

            // 写入后回读一次，刷新当前值显示
            BacnetReadResult result = await _adapter.ReadAsync(SelectedDevice!, obj!, propertyId, ct);
            ReadValueText = result.ValueText;
            ReadTypeText = result.TypeText;
            ReadStatusText = result.StatusText;
        });
    }

    private bool TryBuildObject(out BacnetObjectRef? obj, out int propertyId, out string? error)
    {
        obj = null;
        propertyId = ResolvePropertyId();

        if (SelectedDevice is null)
        {
            error = "请先在设备列表中选择目标设备。";
            return false;
        }

        if (!uint.TryParse(InstanceText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint instance))
        {
            error = "实例号应为非负整数。";
            return false;
        }

        obj = new BacnetObjectRef(SelectedObjectType.Value, instance);
        error = null;
        return true;
    }

    private int ResolvePropertyId()
    {
        if (!string.IsNullOrWhiteSpace(CustomPropertyText)
            && uint.TryParse(CustomPropertyText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint customId))
        {
            return (int)customId;
        }

        return SelectedProperty.Value;
    }

    private async Task RunIoAsync(string action, Func<CancellationToken, Task> operation)
    {
        IoErrorText = string.Empty;
        await _gate.WaitAsync();
        try
        {
            int timeout = ParseTimeout(TimeoutText);
            using var cts = new CancellationTokenSource(timeout);
            await operation(cts.Token);
        }
        catch (Exception ex)
        {
            IoErrorText = ex.Message;
            Error($"{action}失败：" + ex.Message);
            Frames.AddInfo(ProtocolName, SelectedDevice?.AddressText ?? string.Empty,
                $"{action}失败：" + ex.Message, isError: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static int ParsePort(string text)
    {
        if (!int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int port)
            || port is < 1 or > 65535)
        {
            throw new ArgumentException("本地 UDP 端口必须是 1–65535 之间的整数（BACnet 默认 47808）。");
        }

        return port;
    }

    private static int ParseTimeout(string text)
    {
        if (!int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int timeout)
            || timeout is < MinTimeoutMs or > MaxTimeoutMs)
        {
            throw new ArgumentException($"超时时间必须在 {MinTimeoutMs}–{MaxTimeoutMs} ms 之间。");
        }

        return timeout;
    }

    private static int? ParseOptionalLimit(string text, string label)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (!int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            || value is < 0 or > 4194303)
        {
            throw new ArgumentException($"{label} 应为 0–4194303 之间的整数，或留空表示不限制。");
        }

        return value;
    }

    private static IReadOnlyList<OptionItem<string>> EnumerateLocalAddresses()
    {
        var options = new List<OptionItem<string>>();
        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }

                IPInterfaceProperties properties = nic.GetIPProperties();
                foreach (UnicastIPAddressInformation address in properties.UnicastAddresses)
                {
                    if (address.Address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }

                    string ip = address.Address.ToString();
                    bool loopback = IPAddress.IsLoopback(address.Address);
                    string display = loopback ? $"{ip}（回环）" : ip;
                    options.Add(new OptionItem<string>(display, ip));
                }
            }
        }
        catch
        {
            // 枚举失败时保留回退项，避免界面无选项可选
        }

        if (options.Count == 0)
        {
            options.Add(new OptionItem<string>("127.0.0.1（回环）", "127.0.0.1"));
        }

        return options;
    }
}
