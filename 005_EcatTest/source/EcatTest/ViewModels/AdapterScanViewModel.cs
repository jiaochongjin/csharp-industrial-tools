using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EcatTest.Core.Models;
using EcatTest.Services;
using Tools.Wpf.Common.Logging;

namespace EcatTest.ViewModels;

public sealed partial class AdapterScanViewModel : ObservableObject
{
    private readonly IEcatSessionService _session;
    private readonly IEcatMasterService _master;
    private readonly IEsiCatalogService _esi;
    private readonly IAppSettingsService _settings;
    private readonly ILogFeedService _log;
    private bool _initialized;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAdapterSelectionEnabled))]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshAdaptersCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReleaseMasterCommand))]
    [NotifyCanExecuteChangedFor(nameof(RefreshStatesCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string _busyText = "";

    [ObservableProperty]
    private string _lastScanSummary = "尚未扫描。请选择网口后点击“扫描从站”。";

    public AdapterScanViewModel(
        IEcatSessionService session,
        IEcatMasterService master,
        IEsiCatalogService esi,
        IAppSettingsService settings,
        ILogFeedService log)
    {
        _session = session;
        _master = master;
        _esi = esi;
        _settings = settings;
        _log = log;

        _session.PropertyChanged += OnSessionPropertyChanged;
        _session.Slaves.CollectionChanged += OnSlavesChanged;
    }

    public ObservableCollection<EcatAdapterInfo> Adapters => _session.Adapters;

    public ObservableCollection<EcatSlaveInfo> Slaves => _session.Slaves;

    public EcatAdapterInfo? SelectedAdapter
    {
        get => _session.SelectedAdapter;
        set
        {
            if (ReferenceEquals(_session.SelectedAdapter, value) || _session.IsMasterOpen)
            {
                return;
            }

            _session.SelectedAdapter = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedAdapterDetailText));
            OnPropertyChanged(nameof(SelectedAdapterPathText));
            ScanCommand.NotifyCanExecuteChanged();

            if (value is not null)
            {
                _settings.Current.LastAdapterName = value.Name;
                _settings.Save();
                _log.Append(AppLogLevel.Debug, $"选择网口：{value.FriendlyName}（{value.TypeText}，{value.LinkStateText}，{value.Name}）");
            }
        }
    }

    public EcatSlaveInfo? SelectedSlave
    {
        get => _session.SelectedSlave;
        set
        {
            if (ReferenceEquals(_session.SelectedSlave, value))
            {
                return;
            }

            _session.SelectedSlave = value;
            OnPropertyChanged();
        }
    }

    public string SelectedAdapterDetailText => _session.SelectedAdapter is { } a
        ? $"类型：{a.TypeText}  ｜  链路：{a.LinkStateText}  ｜  MAC：{a.MacAddress}  ｜  描述：{a.Description}"
        : "尚未选择网口";

    public string SelectedAdapterPathText => _session.SelectedAdapter is { } a ? "NPF 路径：" + a.Name : "";

    public bool IsAdapterSelectionEnabled => !_session.IsMasterOpen && !IsBusy;

    public bool IsMasterOpen => _session.IsMasterOpen;

    public string MasterStateText => _session.MasterStateText;

    public string SlaveCountText => _session.SlaveCount == 0 ? "从站数量：0" : $"从站数量：{_session.SlaveCount}（点击行可查看详情，选中项会同步到“从站与 SDO”）";

    public string NativeStatusText => _master.IsNativeLoaded ? "SOEM：" + _master.NativeVersionText : "SOEM 桥接未加载：" + _master.NativeVersionText;

    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        if (!_master.IsNativeLoaded)
        {
            _log.Append(AppLogLevel.Error, "未加载 soem_bridge.dll：" + _master.NativeVersionText);
        }
        else
        {
            _log.Append(AppLogLevel.Info, "原生桥接已加载：" + _master.NativeVersionText);
        }

        await RefreshAdaptersAsync();
    }

    [RelayCommand(CanExecute = nameof(CanRefreshAdapters))]
    private async Task RefreshAdaptersAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        BusyText = "正在枚举网口…";
        try
        {
            IReadOnlyList<EcatAdapterInfo> adapters = await Task.Run(() => _master.GetAdapters());
            string? currentName = _session.SelectedAdapter?.Name ?? _settings.Current.LastAdapterName;
            Adapters.Clear();
            foreach (EcatAdapterInfo adapter in adapters)
            {
                Adapters.Add(adapter);
            }

            EcatAdapterInfo? target = Adapters.FirstOrDefault(a => a.Name == currentName)
                ?? Adapters.FirstOrDefault(a => a.IsPhysical && a.IsUp)
                ?? Adapters.FirstOrDefault(a => a.IsPhysical)
                ?? Adapters.FirstOrDefault();
            _session.SelectedAdapter = target;
            OnPropertyChanged(nameof(SelectedAdapter));
            OnPropertyChanged(nameof(SelectedAdapterDetailText));
            OnPropertyChanged(nameof(SelectedAdapterPathText));
            ScanCommand.NotifyCanExecuteChanged();

            if (target is not null)
            {
                _settings.Current.LastAdapterName = target.Name;
                _settings.Save();
            }

            if (adapters.Count == 0)
            {
                _log.Append(AppLogLevel.Warn, "未枚举到可用网口（请确认已安装 64 位 Npcap，并以管理员权限运行）");
            }
            else
            {
                _log.Append(AppLogLevel.Info, $"网口列表已刷新：共 {adapters.Count} 个，当前选择 {target?.FriendlyName ?? "无"}");
            }
        }
        catch (Exception ex)
        {
            _log.Append(AppLogLevel.Error, "枚举网口失败：" + ex.Message);
        }
        finally
        {
            BusyText = "";
            IsBusy = false;
        }
    }

    private bool CanRefreshAdapters() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanScan))]
    private async Task ScanAsync()
    {
        EcatAdapterInfo? adapter = _session.SelectedAdapter;
        if (adapter is null || IsBusy)
        {
            _log.Append(AppLogLevel.Warn, "请先选择要扫描的网口");
            return;
        }

        IsBusy = true;
        BusyText = $"正在扫描从站（{adapter.FriendlyName}）…";
        LastScanSummary = BusyText;
        try
        {
            if (_master.IsCyclicRunning)
            {
                await Task.Run(() => _master.StopCyclic());
                _session.IsCyclicRunning = false;
                _log.Append(AppLogLevel.Info, "扫描前已停止周期收发");
            }

            _log.Append(AppLogLevel.Info, $"开始扫描从站：{adapter.FriendlyName}（{adapter.Name}）");
            LastScanSummary = "正在打开网口并扫描总站…";
            EcatScanResult scan = await Task.Run(() => _master.Scan(adapter));
            IReadOnlyList<EcatSlaveInfo> slaves = await Task.Run(() => _master.ReadSlaves(true));

            _session.IsMasterOpen = _master.IsOpen;
            _session.ReplaceSlaves(slaves);
            _esi.ApplyMatches(_session.Slaves);
            _session.PdoInfo = scan.PdoInfo;
            _session.MasterStateText = scan.SlaveCount > 0
                ? $"已打开：{adapter.FriendlyName}（{scan.SlaveCount} 个从站）"
                : $"已打开：{adapter.FriendlyName}（未发现从站）";

            int esiMatched = _session.Slaves.Count(s => s.IsEsiMatched);
            string pdoText = scan.PdoInfo?.Mapped == true
                ? $"PDO 已映射：IO {scan.PdoInfo.IoSize} B（输出 {scan.PdoInfo.OutputBytes} B / 输入 {scan.PdoInfo.InputBytes} B）"
                : "PDO 未映射";

            LastScanSummary = scan.SlaveCount > 0
                ? $"扫描完成：发现 {scan.SlaveCount} 个从站，耗时 {scan.ElapsedMs:F0} ms；{pdoText}；ESI 匹配 {esiMatched}/{scan.SlaveCount}"
                : $"扫描完成：未发现从站（耗时 {scan.ElapsedMs:F0} ms）。请检查从站供电、网线连接与所选网口。";

            if (scan.SlaveCount > 0)
            {
                _log.Append(AppLogLevel.Info, $"扫描完成：发现 {scan.SlaveCount} 个从站（{adapter.FriendlyName}，耗时 {scan.ElapsedMs:F0} ms）；{pdoText}；ESI 匹配 {esiMatched}/{scan.SlaveCount}");
                if (!string.IsNullOrWhiteSpace(scan.PdoError))
                {
                    _log.Append(AppLogLevel.Warn, "PDO 自动映射警告：" + scan.PdoError);
                }

                if (esiMatched == 0)
                {
                    _log.Append(AppLogLevel.Debug, "当前没有在线从站匹配到已导入的 ESI（可在“从站与 SDO”页导入 ESI XML）");
                }

                foreach (EcatSlaveInfo s in _session.Slaves)
                {
                    _log.Append(AppLogLevel.Debug, $"从站 #{s.Index}：{s.NameText}，Vendor 0x{s.VendorId:X8}，Product 0x{s.ProductCode:X8}，Rev 0x{s.Revision:X8}，状态 {s.StateName}，AL 0x{s.AlStatusCode:X4}，ESI {s.EsiMatchText}");
                }
            }
            else
            {
                _log.Append(AppLogLevel.Warn, $"扫描完成：未发现从站（网口：{adapter.FriendlyName}，耗时 {scan.ElapsedMs:F0} ms）。请检查从站供电、网线连接、网卡选择以及 Npcap 驱动。");
            }
        }
        catch (Exception ex)
        {
            _session.IsMasterOpen = _master.IsOpen;
            _session.IsCyclicRunning = false;
            _session.PdoInfo = null;
            _session.ClearSlaves();
            _session.MasterStateText = "未打开（扫描失败）";
            LastScanSummary = "扫描失败：" + ex.Message;
            _log.Append(AppLogLevel.Error, $"扫描从站失败（{adapter.FriendlyName}）：{ex.Message}");
        }
        finally
        {
            BusyText = "";
            IsBusy = false;
            OnPropertyChanged(nameof(MasterStateText));
            OnPropertyChanged(nameof(SlaveCountText));
            OnPropertyChanged(nameof(SelectedAdapterDetailText));
        }
    }

    private bool CanScan() => !IsBusy && _session.SelectedAdapter is not null;

    [RelayCommand(CanExecute = nameof(CanRefreshStates))]
    private async Task RefreshStatesAsync()
    {
        if (IsBusy || !_session.IsMasterOpen)
        {
            return;
        }

        IsBusy = true;
        BusyText = "正在刷新从站状态…";
        try
        {
            IReadOnlyList<EcatSlaveInfo> native = await Task.Run(() => _master.ReadSlaves(true));
            _session.MergeNativeSlaves(native);
            _esi.ApplyMatches(_session.Slaves);
            LastScanSummary = $"状态已刷新：{DateTime.Now:HH:mm:ss}，共 {_session.Slaves.Count} 个从站";
            _log.Append(AppLogLevel.Debug, $"已刷新从站状态（共 {_session.Slaves.Count} 个）");
        }
        catch (Exception ex)
        {
            _log.Append(AppLogLevel.Error, "刷新从站状态失败：" + ex.Message);
        }
        finally
        {
            BusyText = "";
            IsBusy = false;
        }
    }

    private bool CanRefreshStates() => !IsBusy && _session.IsMasterOpen && _session.SlaveCount > 0;

    [RelayCommand(CanExecute = nameof(CanReleaseMaster))]
    private async Task ReleaseMasterAsync()
    {
        if (IsBusy || !_session.IsMasterOpen)
        {
            return;
        }

        string adapterName = _session.SelectedAdapter?.FriendlyName ?? "当前网口";
        IsBusy = true;
        BusyText = "正在释放网卡…";
        try
        {
            if (_master.IsCyclicRunning)
            {
                await Task.Run(() => _master.StopCyclic());
                _session.IsCyclicRunning = false;
            }

            await Task.Run(() => _master.CloseMaster());
            _session.IsMasterOpen = false;
            _session.IsCyclicRunning = false;
            _session.PdoInfo = null;
            _session.MasterStateText = "未打开（总线已释放）";
            LastScanSummary = "已释放网卡；上方从站列表为上次扫描结果。";
            _log.Append(AppLogLevel.Info, $"已释放网卡：{adapterName}");
        }
        catch (Exception ex)
        {
            _log.Append(AppLogLevel.Error, "释放网卡失败：" + ex.Message);
        }
        finally
        {
            BusyText = "";
            IsBusy = false;
            OnPropertyChanged(nameof(MasterStateText));
        }
    }

    private bool CanReleaseMaster() => !IsBusy && _session.IsMasterOpen;

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(IEcatSessionService.IsMasterOpen) or nameof(IEcatSessionService.IsCyclicRunning) or nameof(IEcatSessionService.SelectedSlave))
        {
            OnPropertyChanged(nameof(IsAdapterSelectionEnabled));
            OnPropertyChanged(nameof(IsMasterOpen));
            OnPropertyChanged(nameof(MasterStateText));
            OnPropertyChanged(nameof(SelectedSlave));
            ScanCommand.NotifyCanExecuteChanged();
            RefreshAdaptersCommand.NotifyCanExecuteChanged();
            ReleaseMasterCommand.NotifyCanExecuteChanged();
            RefreshStatesCommand.NotifyCanExecuteChanged();
        }
    }

    private void OnSlavesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(SlaveCountText));
        RefreshStatesCommand.NotifyCanExecuteChanged();
    }
}


