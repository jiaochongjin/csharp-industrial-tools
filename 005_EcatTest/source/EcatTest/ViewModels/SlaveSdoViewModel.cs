using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EcatTest.Core.Models;
using EcatTest.Core.Parsing;
using EcatTest.Services;
using Microsoft.Win32;
using Tools.Wpf.Common.Logging;

namespace EcatTest.ViewModels;

public sealed partial class SlaveSdoViewModel : ObservableObject
{
    private readonly IEcatSessionService _session;
    private readonly IEcatMasterService _master;
    private readonly IEsiCatalogService _esi;
    private readonly IAppSettingsService _settings;
    private readonly ILogFeedService _log;
    private readonly IFolderPickerService _folderPicker;
    private bool _initialized;
    private bool _suppressEsiSync;

    [ObservableProperty]
    private string _selectedSlaveTitle = "未选择从站";

    [ObservableProperty]
    private string _selectedSlaveDetail = "尚未选择从站（请在“适配器与扫描”页扫描并选择）";

    [ObservableProperty]
    private string _selectedEsiMatchText = "";

    [ObservableProperty]
    private StateOption? _selectedStateTarget;

    [ObservableProperty]
    private string _stateResultText = "尚未执行状态切换";

    [ObservableProperty]
    private bool _isStateBusy;

    [ObservableProperty]
    private string _sdoIndexText = "0x1018";

    [ObservableProperty]
    private string _sdoSubIndexText = "0";

    [ObservableProperty]
    private SdoDataType? _selectedSdoDataType;

    [ObservableProperty]
    private string _sdoTimeoutText = "1000";

    [ObservableProperty]
    private string _sdoWriteValueText = "";

    [ObservableProperty]
    private string _sdoReadResultText = "尚未读取";

    [ObservableProperty]
    private string _sdoWriteResultText = "尚未写入";

    [ObservableProperty]
    private string _sdoAbortText = "—";

    [ObservableProperty]
    private string _sdoRawBytesText = "";

    [ObservableProperty]
    private string _sdoFilledFromObjectText = "";

    [ObservableProperty]
    private bool _isSdoBusy;

    [ObservableProperty]
    private string _esiStatusText = "ESI 目录就绪，可导入 XML 文件或文件夹。";

    [ObservableProperty]
    private string _importedCountText = "已导入 0 个设备";

    [ObservableProperty]
    private EsiDevice? _selectedImportedDevice;

    [ObservableProperty]
    private EsiObjectNode? _selectedObjectNode;

    [ObservableProperty]
    private string _objectTreeEmptyText = "当前从站未匹配 ESI 设备，导入 ESI 后可在“从站与 SDO”页选择对应设备。";

    [ObservableProperty]
    private bool _isEsiBusy;

    public SlaveSdoViewModel(
        IEcatSessionService session,
        IEcatMasterService master,
        IEsiCatalogService esi,
        IAppSettingsService settings,
        ILogFeedService log,
        IFolderPickerService folderPicker)
    {
        _session = session;
        _master = master;
        _esi = esi;
        _settings = settings;
        _log = log;
        _folderPicker = folderPicker;

        SelectedStateTarget = EcatStateHelper.StateOptions.FirstOrDefault(o => o.Value == EcatStateHelper.PreOp);
        SelectedSdoDataType = Core.Models.SdoDataTypes.FindByName("UINT32");
        SdoTimeoutText = settings.Current.SdoTimeoutMs.ToString(CultureInfo.InvariantCulture);

        _session.PropertyChanged += OnSessionPropertyChanged;
        _session.Slaves.CollectionChanged += OnSlavesChanged;
        _esi.CatalogChanged += OnCatalogChanged;
    }

    public ObservableCollection<EcatSlaveInfo> Slaves => _session.Slaves;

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
            RefreshSelectedSlaveUi();
        }
    }

    public IReadOnlyList<StateOption> StateOptions => EcatStateHelper.StateOptions;

    public IReadOnlyList<SdoDataType> SdoDataTypes => Core.Models.SdoDataTypes.All;

    public ObservableCollection<EsiDevice> ImportedDevices { get; } = [];

    public ObservableCollection<EsiObjectNode> ObjectTree { get; } = [];

    public string EsiDirectoryText => _esi.EsiDirectory;

    public bool IsMasterOpen => _session.IsMasterOpen;

    public bool IsCyclicRunning => _session.IsCyclicRunning;

    public string StateLockHint
    {
        get
        {
            if (_session.IsCyclicRunning)
            {
                return "周期收发运行中：请先在“过程数据”页停止周期，再切换从站状态。";
            }

            if (!_session.IsMasterOpen)
            {
                return "主站尚未打开：请先到“适配器与扫描”页扫描从站。";
            }

            if (_session.SelectedSlave is null)
            {
                return "请先选择一个在线从站。";
            }

            return "";
        }
    }

    public string EsiImportHint => $"ESI 目录：{_esi.EsiDirectory}（支持拖拽 XML 文件/文件夹到左侧导入列表）";

    public void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        SyncEsiFromService(null);
        RefreshSelectedSlaveUi();
    }

    partial void OnSelectedImportedDeviceChanged(EsiDevice? value)
    {
        RemoveEsiCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(SelectedImportedDeviceDetail));
        if (_session.SelectedSlave is null)
        {
            // 未选择在线从站时，对象字典树预览当前已导入的 ESI 设备，便于确认导入结果并双击填入 SDO 表单。
            if (value is not null)
            {
                BuildObjectTree(value, preview: true);
            }
            else
            {
                ObjectTree.Clear();
                SelectedObjectNode = null;
                ObjectTreeEmptyText = "未选择从站";
            }
        }
    }

    public string SelectedImportedDeviceDetail => SelectedImportedDevice is { } d
        ? $"Vendor：{d.VendorName}（0x{d.VendorId:X8}） ｜ Product：0x{d.ProductCode:X8} ｜ Revision：0x{d.Revision:X8} ｜ 来源：{d.SourceFileName}\nDC：{d.DcModes}\n{d.PdoSummary}\n对象字典：{d.Objects.Count} 项"
        : "选择上方 ESI 设备可查看 DC 模式与 PDO 摘要。";

    partial void OnSelectedObjectNodeChanged(EsiObjectNode? value)
    {
        FillSelectedObjectCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsEsiBusyChanged(bool value)
    {
        RemoveEsiCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsSdoBusyChanged(bool value)
    {
        SdoReadCommand.NotifyCanExecuteChanged();
        SdoWriteCommand.NotifyCanExecuteChanged();
        QuickReadCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsStateBusyChanged(bool value)
    {
        ApplyStateCommand.NotifyCanExecuteChanged();
        ApplyStateAllCommand.NotifyCanExecuteChanged();
    }

    // ---------------- ESI ----------------

    [RelayCommand]
    private async Task ImportEsiFilesAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择 ESI XML 文件（可多选）",
            Filter = "ESI XML 文件 (*.xml)|*.xml|所有文件 (*.*)|*.*",
            Multiselect = true,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(Application.Current?.MainWindow) == true)
        {
            await ImportPathsAsync(dialog.FileNames);
        }
    }

    [RelayCommand]
    private async Task ImportEsiDirectoryAsync()
    {
        string? folder = _folderPicker.PickFolder("选择包含 ESI XML 的文件夹", _esi.EsiDirectory);
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        await ImportPathsAsync(new[] { folder });
    }

    public async Task ImportPathsAsync(IEnumerable<string> paths)
    {
        if (IsEsiBusy)
        {
            return;
        }

        string[] array = paths.Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();
        if (array.Length == 0)
        {
            return;
        }

        IsEsiBusy = true;
        EsiStatusText = "正在解析 ESI XML…";
        try
        {
            EsiImportResult result = await Task.Run(() => _esi.ImportPaths(array));
            SyncEsiFromService(result);
            foreach (string err in result.Errors.Take(20))
            {
                _log.Append(AppLogLevel.Warn, "ESI 导入警告：" + err);
            }

            if (result.AddedFiles > 0 || result.AddedDevices > 0)
            {
                _log.Append(AppLogLevel.Info, "ESI 导入完成：" + result.BuildSummary());
            }
            else if (result.Errors.Count == 0)
            {
                _log.Append(AppLogLevel.Warn, "ESI 导入：" + result.BuildSummary());
            }
        }
        catch (Exception ex)
        {
            EsiStatusText = "ESI 导入失败：" + ex.Message;
            _log.Append(AppLogLevel.Error, "ESI 导入失败：" + ex.Message);
        }
        finally
        {
            IsEsiBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRemoveEsi))]
    private async Task RemoveEsiAsync()
    {
        EsiDevice? device = SelectedImportedDevice;
        if (device is null || IsEsiBusy)
        {
            return;
        }

        string file = device.SourceFile;
        string fileName = Path.GetFileName(file);
        IsEsiBusy = true;
        try
        {
            await Task.Run(() => _esi.RemoveFile(file));
            SyncEsiFromService(null);
            EsiStatusText = $"已删除 ESI 文件：{fileName}，在线从站匹配结果已重新计算";
            _log.Append(AppLogLevel.Info, $"已删除 ESI 文件：{fileName}（{device.Name}）");
        }
        catch (Exception ex)
        {
            _log.Append(AppLogLevel.Error, $"删除 ESI 文件失败：{ex.Message}");
            EsiStatusText = "删除失败：" + ex.Message;
        }
        finally
        {
            IsEsiBusy = false;
        }
    }

    private bool CanRemoveEsi() => SelectedImportedDevice is not null && !IsEsiBusy;

    private void OnCatalogChanged()
    {
        if (!Application.Current.Dispatcher.CheckAccess())
        {
            Application.Current.Dispatcher.BeginInvoke(() => SyncEsiFromService(null));
            return;
        }

        SyncEsiFromService(null);
    }

    private void SyncEsiFromService(EsiImportResult? importResult)
    {
        if (_suppressEsiSync)
        {
            return;
        }

        _suppressEsiSync = true;
        try
        {
            string? selectedKey = SelectedImportedDevice is { } cur ? $"{cur.SourceFile}|{cur.VendorId}|{cur.ProductCode}|{cur.Revision}" : null;
            IReadOnlyList<EsiDevice> devices = _esi.Devices;
            ImportedDevices.Clear();
            foreach (EsiDevice d in devices)
            {
                ImportedDevices.Add(d);
            }

            SelectedImportedDevice = ImportedDevices.FirstOrDefault(d => $"{d.SourceFile}|{d.VendorId}|{d.ProductCode}|{d.Revision}" == selectedKey)
                ?? ImportedDevices.FirstOrDefault();
            int files = devices.Select(d => d.SourceFile).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            ImportedCountText = $"已导入 {devices.Count} 个设备 / {files} 个文件";

            _esi.ApplyMatches(_session.Slaves);
            RefreshSelectedSlaveUi();

            if (importResult is not null)
            {
                EsiStatusText = importResult.BuildSummary();
            }
            else
            {
                IReadOnlyList<string> errors = _esi.LoadErrors;
                EsiStatusText = errors.Count == 0
                    ? "ESI 目录就绪；支持拖拽 XML 文件/文件夹或点击按钮导入。"
                    : $"ESI 载入完成，存在 {errors.Count} 项解析错误（详见运行日志）。";
                foreach (string err in errors.Take(10))
                {
                    _log.Append(AppLogLevel.Debug, "ESI 载入解析：" + err);
                }
            }
        }
        finally
        {
            _suppressEsiSync = false;
        }
    }

    // ---------------- 状态切换 ----------------

    [RelayCommand(CanExecute = nameof(CanApplyState))]
    private async Task ApplyStateAsync()
    {
        EcatSlaveInfo? slave = _session.SelectedSlave;
        StateOption? target = SelectedStateTarget;
        if (slave is null || target is null)
        {
            return;
        }

        await ExecuteStateChangeAsync(slave.Index, target, all: false);
    }

    [RelayCommand(CanExecute = nameof(CanApplyState))]
    private async Task ApplyStateAllAsync()
    {
        StateOption? target = SelectedStateTarget;
        if (target is null)
        {
            return;
        }

        await ExecuteStateChangeAsync(0, target, all: true);
    }

    private bool CanApplyState() => !IsStateBusy && _session.IsMasterOpen && _session.SelectedSlave is not null && !_session.IsCyclicRunning;

    private async Task ExecuteStateChangeAsync(int slaveIndex, StateOption target, bool all)
    {
        IsStateBusy = true;
        StateResultText = $"正在切换到 {target.Name}…";
        string who = all ? "全部从站" : $"从站 #{slaveIndex}";
        _log.Append(AppLogLevel.Info, $"请求状态切换：{who} → {target.Name}");
        try
        {
            EcatStateChangeResult result = await Task.Run(() => _master.SetState(slaveIndex, target.Value, 2000));
            IReadOnlyList<EcatSlaveInfo> native = await Task.Run(() => _master.ReadSlaves(true));
            _session.MergeNativeSlaves(native);
            _esi.ApplyMatches(_session.Slaves);
            if (result.PdoInfo is not null)
            {
                _session.PdoInfo = result.PdoInfo;
            }

            if (result.Success)
            {
                StateResultText = $"{who} 已切换到 {target.Name}（实际 {EcatStateHelper.StateName(result.ActualState & 0x0F)}，耗时 {result.ElapsedMs:F0} ms）";
                _log.Append(AppLogLevel.Info, $"状态切换成功：{who} → {target.Name}（耗时 {result.ElapsedMs:F0} ms）");
            }
            else
            {
                string alText = result.AlStatusCode == 0
                    ? "0x0000 无错误"
                    : $"0x{result.AlStatusCode:X4} {EcatAlStatusCodes.Describe(result.AlStatusCode)}";
                StateResultText = $"切换失败：{result.Error}（实际状态 {EcatStateHelper.StateName(result.ActualState & 0x0F)}，AL {alText}，耗时 {result.ElapsedMs:F0} ms）";
                _log.Append(AppLogLevel.Error, $"状态切换失败：{who} → {target.Name}：{result.Error}（AL {alText}）");
            }

            RefreshSelectedSlaveUi();
        }
        catch (Exception ex)
        {
            StateResultText = "状态切换异常：" + ex.Message;
            _log.Append(AppLogLevel.Error, $"状态切换异常：{ex.Message}");
        }
        finally
        {
            IsStateBusy = false;
            ApplyStateCommand.NotifyCanExecuteChanged();
            ApplyStateAllCommand.NotifyCanExecuteChanged();
        }
    }

    // ---------------- SDO ----------------

    [RelayCommand(CanExecute = nameof(CanSdo))]
    private async Task SdoReadAsync()
    {
        await ExecuteSdoReadFromFieldsAsync();
    }

    [RelayCommand(CanExecute = nameof(CanSdo))]
    private async Task SdoWriteAsync()
    {
        await ExecuteSdoWriteFromFieldsAsync();
    }

    [RelayCommand(CanExecute = nameof(CanSdo))]
    private async Task QuickReadAsync(string? indexHex)
    {
        if (!TryParseIndex(indexHex, out ushort index))
        {
            return;
        }

        SdoIndexText = $"0x{index:X4}";
        SdoSubIndexText = "0";
        SelectedSdoDataType = PickQuickDataType(index, _session.SelectedSlave?.EsiDevice);
        SdoFilledFromObjectText = $"快捷读取 0x{index:X4}:00 → {SelectedSdoDataType?.Name}";
        await ExecuteSdoReadFromFieldsAsync();
    }

    private bool CanSdo() => !IsSdoBusy && _session.IsMasterOpen && _session.SelectedSlave is not null;

    private async Task ExecuteSdoReadFromFieldsAsync()
    {
        EcatSlaveInfo? slave = _session.SelectedSlave;
        if (slave is null || IsSdoBusy)
        {
            return;
        }

        if (!TryParseSdoInputs(out ushort index, out byte subIndex, out int timeoutMs, out SdoDataType type, out string error))
        {
            SdoReadResultText = "输入无效：" + error;
            SdoAbortText = "—";
            _log.Append(AppLogLevel.Warn, "SDO 读取参数无效：" + error);
            return;
        }

        IsSdoBusy = true;
        SdoReadResultText = "正在读取…";
        try
        {
            SdoResult result = await Task.Run(() => _master.SdoRead(slave.Index, index, subIndex, timeoutMs));
            if (result.Success)
            {
                string decoded = SdoValueCodec.Decode(type, result.Data, result.Length);
                SdoReadResultText = $"成功（{result.Length} 字节，{result.ElapsedMs:F0} ms）：{decoded}";
                SdoRawBytesText = HexFormat.ToSpacedHex(result.Data.Take(result.Length).ToArray());
                SdoAbortText = "无（0x00000000）";
                SdoFilledFromObjectText = "";
                _log.Append(AppLogLevel.Info, $"SDO 读取成功：从站 #{slave.Index} 0x{index:X4}:{subIndex:X2} [{type.Name}] = {decoded}（{result.Length} 字节，{result.ElapsedMs:F0} ms）");
            }
            else
            {
                string abort = SdoValueCodec.DescribeAbort(result.AbortCode);
                SdoReadResultText = "失败：" + result.Error;
                SdoRawBytesText = "";
                SdoAbortText = abort;
                _log.Append(AppLogLevel.Error, $"SDO 读取失败：从站 #{slave.Index} 0x{index:X4}:{subIndex:X2} [{type.Name}]：{result.Error}（{abort}，{result.ElapsedMs:F0} ms）");
            }
        }
        catch (Exception ex)
        {
            SdoReadResultText = "异常：" + ex.Message;
            _log.Append(AppLogLevel.Error, $"SDO 读取异常：{ex.Message}");
        }
        finally
        {
            IsSdoBusy = false;
        }
    }

    private async Task ExecuteSdoWriteFromFieldsAsync()
    {
        EcatSlaveInfo? slave = _session.SelectedSlave;
        if (slave is null || IsSdoBusy)
        {
            return;
        }

        if (!TryParseSdoInputs(out ushort index, out byte subIndex, out int timeoutMs, out SdoDataType type, out string error))
        {
            SdoWriteResultText = "输入无效：" + error;
            SdoAbortText = "—";
            _log.Append(AppLogLevel.Warn, "SDO 写入参数无效：" + error);
            return;
        }

        if (!SdoValueCodec.TryEncode(type, SdoWriteValueText, out byte[] data, out string encodeError))
        {
            SdoWriteResultText = "写入值无效：" + encodeError;
            SdoAbortText = "—";
            _log.Append(AppLogLevel.Warn, "SDO 写入值无效：" + encodeError);
            return;
        }

        IsSdoBusy = true;
        SdoWriteResultText = "正在写入…";
        try
        {
            SdoResult result = await Task.Run(() => _master.SdoWrite(slave.Index, index, subIndex, data, timeoutMs));
            if (result.Success)
            {
                SdoWriteResultText = $"成功（{data.Length} 字节，{result.ElapsedMs:F0} ms）：{HexFormat.ToSpacedHex(data)}";
                SdoAbortText = "无（0x00000000）";
                _log.Append(AppLogLevel.Info, $"SDO 写入成功：从站 #{slave.Index} 0x{index:X4}:{subIndex:X2} [{type.Name}] ← {HexFormat.ToSpacedHex(data)}（{result.ElapsedMs:F0} ms）");
            }
            else
            {
                string abort = SdoValueCodec.DescribeAbort(result.AbortCode);
                SdoWriteResultText = "失败：" + result.Error;
                SdoAbortText = abort;
                _log.Append(AppLogLevel.Error, $"SDO 写入失败：从站 #{slave.Index} 0x{index:X4}:{subIndex:X2} [{type.Name}]：{result.Error}（{abort}，{result.ElapsedMs:F0} ms）");
            }
        }
        catch (Exception ex)
        {
            SdoWriteResultText = "异常：" + ex.Message;
            _log.Append(AppLogLevel.Error, $"SDO 写入异常：{ex.Message}");
        }
        finally
        {
            IsSdoBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanFillSelectedObject))]
    private void FillSelectedObject()
    {
        FillFromObjectNode(SelectedObjectNode);
    }

    private bool CanFillSelectedObject() => SelectedObjectNode is not null;

    public void FillFromObjectNode(EsiObjectNode? node)
    {
        if (node is null)
        {
            return;
        }

        SdoIndexText = $"0x{node.Index:X4}";
        SdoSubIndexText = node.SubIndex.ToString(CultureInfo.InvariantCulture);
        SelectedSdoDataType = Core.Models.SdoDataTypes.FromEsiType(node.DataType);
        if (!string.IsNullOrWhiteSpace(node.DefaultValue))
        {
            SdoWriteValueText = node.DefaultValue;
        }

        SdoFilledFromObjectText = $"已从 ESI 对象字典填入：0x{node.Index:X4}:{node.SubIndex:X2} {node.Name} → {SelectedSdoDataType.Name}";
        _log.Append(AppLogLevel.Debug, $"对象字典 → SDO 表单：0x{node.Index:X4}:{node.SubIndex:X2} {node.Name}（{node.DataType} → {SelectedSdoDataType.Name}）");
    }

    private bool TryParseSdoInputs(out ushort index, out byte subIndex, out int timeoutMs, out SdoDataType type, out string error)
    {
        index = 0;
        subIndex = 0;
        timeoutMs = 1000;
        type = SelectedSdoDataType ?? Core.Models.SdoDataTypes.FindByName("UINT32");
        error = "";
        if (!TryParseIndex(SdoIndexText, out index))
        {
            error = "Index 需为 1~4 位十六进制（例如 0x1018）";
            return false;
        }

        if (!TryParseSubIndex(SdoSubIndexText, out subIndex))
        {
            error = "SubIndex 需为 0~255（十进制或 0x00）";
            return false;
        }

        if (!int.TryParse(SdoTimeoutText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out timeoutMs) || timeoutMs is < 1 or > 60000)
        {
            error = "超时需为 1~60000 ms 的整数";
            return false;
        }

        if (_settings.Current.SdoTimeoutMs != timeoutMs)
        {
            _settings.Current.SdoTimeoutMs = timeoutMs;
            _settings.Save();
        }

        return true;
    }

    private static bool TryParseIndex(string? text, out ushort index)
    {
        index = 0;
        string t = (text ?? "").Trim();
        if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase) || t.StartsWith("#x", StringComparison.OrdinalIgnoreCase))
        {
            t = t[2..];
        }

        if (t.Length is < 1 or > 4 || t.Any(c => !Uri.IsHexDigit(c)))
        {
            return false;
        }

        return ushort.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out index);
    }

    private static bool TryParseSubIndex(string? text, out byte sub)
    {
        sub = 0;
        string t = (text ?? "").Trim();
        if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase) || t.StartsWith("#x", StringComparison.OrdinalIgnoreCase))
        {
            return byte.TryParse(t[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out sub);
        }

        return byte.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out sub);
    }

    private static SdoDataType PickQuickDataType(ushort index, EsiDevice? device)
    {
        if (device is not null)
        {
            EsiObject? obj = device.Objects.FirstOrDefault(o => o.Index == index);
            if (obj is not null && !string.IsNullOrWhiteSpace(obj.DataType))
            {
                string upper = obj.DataType.ToUpperInvariant();
                if (upper is not ("RECORD" or "ARRAY" or "RECORDS" or "OCTET_STRING" or "DOMAIN"))
                {
                    return Core.Models.SdoDataTypes.FromEsiType(obj.DataType);
                }
            }
        }

        return index switch
        {
            0x1000 => Core.Models.SdoDataTypes.FindByName("UINT32"),
            0x1008 => Core.Models.SdoDataTypes.FindByName("VISIBLE_STRING"),
            _ => Core.Models.SdoDataTypes.FindByName("UINT8")
        };
    }

    private void RefreshSelectedSlaveUi()
    {
        EcatSlaveInfo? slave = _session.SelectedSlave;
        if (slave is null)
        {
            SelectedSlaveTitle = "未选择从站";
            SelectedSlaveDetail = "尚未选择从站（请在“适配器与扫描”页扫描并在列表中选择）";
            SelectedEsiMatchText = "";
            if (SelectedImportedDevice is { } imported)
            {
                BuildObjectTree(imported, preview: true);
            }
            else
            {
                ObjectTree.Clear();
                ObjectTreeEmptyText = "未选择从站";
                SelectedObjectNode = null;
            }
        }
        else
        {
            SelectedSlaveTitle = slave.DisplayTitle;
            SelectedSlaveDetail = slave.DetailText;
            SelectedEsiMatchText = "ESI 匹配：" + slave.EsiMatchText;
            BuildObjectTree(slave.EsiDevice);
        }

        OnPropertyChanged(nameof(StateLockHint));
        ApplyStateCommand.NotifyCanExecuteChanged();
        ApplyStateAllCommand.NotifyCanExecuteChanged();
        SdoReadCommand.NotifyCanExecuteChanged();
        SdoWriteCommand.NotifyCanExecuteChanged();
        QuickReadCommand.NotifyCanExecuteChanged();
    }

    private void BuildObjectTree(EsiDevice? device, bool preview = false)
    {
        ObjectTree.Clear();
        if (device is null)
        {
            ObjectTreeEmptyText = "当前从站未匹配 ESI 设备；导入 ESI XML 后会自动按 Vendor/Product/Revision 匹配。";
            SelectedObjectNode = null;
            return;
        }

        if (device.Objects.Count == 0)
        {
            ObjectTreeEmptyText = "该 ESI 设备未提供对象字典。";
            SelectedObjectNode = null;
            return;
        }

        foreach (EsiObject obj in device.Objects.OrderBy(o => o.Index))
        {
            var children = new List<EsiObjectNode>();
            foreach (EsiSubObject si in obj.SubItems.OrderBy(s => s.SubIndex ?? 255))
            {
                children.Add(new EsiObjectNode
                {
                    Index = obj.Index,
                    SubIndex = si.SubIndex ?? 0,
                    Name = si.Name,
                    DataType = si.DataType,
                    BitSize = si.BitSize,
                    Access = si.Access,
                    DefaultValue = si.DefaultValue,
                    IsSubItem = true
                });
            }

            ObjectTree.Add(new EsiObjectNode
            {
                Index = obj.Index,
                SubIndex = 0,
                Name = obj.Name,
                DataType = obj.DataType,
                BitSize = obj.BitSize,
                Access = obj.Access,
                DefaultValue = obj.DefaultValue,
                IsSubItem = false,
                Children = children
            });
        }

        ObjectTreeEmptyText = preview ? "未选择在线从站：当前显示已导入 ESI 设备的对象字典预览。" : "";
        SelectedObjectNode = null;
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IEcatSessionService.SelectedSlave))
        {
            OnPropertyChanged(nameof(SelectedSlave));
            RefreshSelectedSlaveUi();
        }
        else if (e.PropertyName is nameof(IEcatSessionService.IsMasterOpen) or nameof(IEcatSessionService.IsCyclicRunning))
        {
            OnPropertyChanged(nameof(IsMasterOpen));
            OnPropertyChanged(nameof(IsCyclicRunning));
            OnPropertyChanged(nameof(StateLockHint));
            ApplyStateCommand.NotifyCanExecuteChanged();
            ApplyStateAllCommand.NotifyCanExecuteChanged();
            SdoReadCommand.NotifyCanExecuteChanged();
            SdoWriteCommand.NotifyCanExecuteChanged();
            QuickReadCommand.NotifyCanExecuteChanged();
        }
    }

    private void OnSlavesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshSelectedSlaveUi();
    }
}