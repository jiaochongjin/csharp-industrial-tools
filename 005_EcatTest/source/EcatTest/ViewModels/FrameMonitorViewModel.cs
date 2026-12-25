using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EcatTest.Core.Collections;
using EcatTest.Core.Models;
using EcatTest.Core.Parsing;
using EcatTest.Services;
using Microsoft.Win32;
using Tools.Wpf.Common.Logging;

namespace EcatTest.ViewModels;

public sealed class DirectionFilterOption
{
    public DirectionFilterOption(string label, int value)
    {
        Label = label;
        Value = value;
    }

    public string Label { get; }

    public int Value { get; }
}

public sealed partial class FrameMonitorViewModel : ObservableObject
{
    private readonly IFrameCaptureService _capture;
    private readonly IAppSettingsService _settings;
    private readonly ILogFeedService _log;
    private readonly List<EcatFrameRecord> _empty = [];
    private Timer? _timer;
    private int _tickBusy;
    private long _lastSequence;
    private long _clearVersion;
    private long _droppedTotal;
    private bool _initialized;
    private bool _suppressFilterPersist;

    [ObservableProperty]
    private RangeObservableCollection<EcatFrameRecord> _displayFrames = new();

    [ObservableProperty]
    private bool _isMonitoring;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartMonitoringCommand))]
    [NotifyCanExecuteChangedFor(nameof(PauseMonitoringCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportPcapCommand))]
    private bool _isExporting;

    [ObservableProperty]
    private bool _showEthercatOnly;

    [ObservableProperty]
    private DirectionFilterOption? _selectedDirectionOption;

    [ObservableProperty]
    private string _selectedCommandOption = "全部";

    [ObservableProperty]
    private bool _autoScroll;

    [ObservableProperty]
    private string _maxRetainedText = "5000";

    [ObservableProperty]
    private string _retainedLimitHintText = "范围 100 ~ 100000 条，点击“应用”保存";

    [ObservableProperty]
    private string _statusText = "尚未开始监控";

    [ObservableProperty]
    private string _exportStatusText = "尚未导出";

    [ObservableProperty]
    private EcatFrameRecord? _selectedFrame;

    [ObservableProperty]
    private string _selectedFrameSummary = "选择一条报文查看详情（十六进制字节与 EtherCAT 数据报解析）。";

    [ObservableProperty]
    private string _selectedFrameHexText = "";

    [ObservableProperty]
    private string _selectedFrameDatagramsText = "";

    public FrameMonitorViewModel(
        IFrameCaptureService capture,
        IAppSettingsService settings,
        ILogFeedService log)
    {
        _capture = capture;
        _settings = settings;
        _log = log;

        DirectionOptions =
        [
            new DirectionFilterOption("全部方向", 0),
            new DirectionFilterOption("仅发送 TX", 1),
            new DirectionFilterOption("仅接收 RX", 2)
        ];

        CommandOptions =
        [
            "全部", "APRD", "APWR", "APRW", "FPRD", "FPWR", "FPRW",
            "BRD", "BWR", "BRW", "LRD", "LWR", "LRW", "ARMW", "FRMW"
        ];

        AppSettings s = settings.Current;
        _suppressFilterPersist = true;
        _showEthercatOnly = s.FrameShowEthercatOnly;
        _selectedDirectionOption = DirectionOptions.FirstOrDefault(o => o.Value == s.FrameDirectionFilter) ?? DirectionOptions[0];
        _selectedCommandOption = CommandOptions.Contains(s.FrameCommandFilter ?? "全部") ? (s.FrameCommandFilter ?? "全部") : "全部";
        _autoScroll = s.FrameAutoScroll;
        _maxRetainedText = s.FrameMaxRetained.ToString(CultureInfo.InvariantCulture);
        IsMonitoring = capture.IsMonitoring;
        _suppressFilterPersist = false;
    }

    public IReadOnlyList<DirectionFilterOption> DirectionOptions { get; }

    public IReadOnlyList<string> CommandOptions { get; }

    public bool HasSelectedFrame => SelectedFrame is not null;

    public void Initialize()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        _capture.MaxRetained = _settings.Current.FrameMaxRetained;
        IsMonitoring = _capture.IsMonitoring;
        _clearVersion = _capture.ClearVersion;
        _lastSequence = 0;
        RebuildFromService();
        EnsureTimer();
        StartMonitoringCommand.NotifyCanExecuteChanged();
        PauseMonitoringCommand.NotifyCanExecuteChanged();
    }

    partial void OnShowEthercatOnlyChanged(bool value)
    {
        if (_suppressFilterPersist)
        {
            return;
        }

        PersistAndRefresh(nameof(ShowEthercatOnly), value);
    }

    partial void OnSelectedDirectionOptionChanged(DirectionFilterOption? value)
    {
        if (_suppressFilterPersist || value is null)
        {
            return;
        }

        PersistAndRefresh(nameof(SelectedDirectionOption), value.Value);
    }

    partial void OnSelectedCommandOptionChanged(string value)
    {
        if (_suppressFilterPersist)
        {
            return;
        }

        PersistAndRefresh(nameof(SelectedCommandOption), value ?? "全部");
    }

    partial void OnAutoScrollChanged(bool value)
    {
        if (_suppressFilterPersist)
        {
            return;
        }

        _settings.Current.FrameAutoScroll = value;
        _settings.Save();
    }

    partial void OnSelectedFrameChanged(EcatFrameRecord? value)
    {
        OnPropertyChanged(nameof(HasSelectedFrame));
        if (value is null)
        {
            SelectedFrameSummary = "选择一条报文查看详情（十六进制字节与 EtherCAT 数据报解析）。";
            SelectedFrameHexText = "";
            SelectedFrameDatagramsText = "";
            return;
        }

        SelectedFrameSummary =
            $"序号 #{value.Sequence}  ｜  {value.DirectionText}  ｜  长度 {value.Length} 字节  ｜  时间 {value.TimeText}\n" +
            $"源 MAC {value.SourceMac} → 目的 MAC {value.DestMac}  ｜  EtherType {value.EtherTypeText}  ｜  {(value.IsEthercat ? "EtherCAT" : "非 EtherCAT")}\n" +
            $"命令摘要：{value.CommandSummary}  ｜  数据报：{value.DatagramSummary}  ｜  WKC：{value.WkcSummary}";
        SelectedFrameHexText = value.Bytes.Length > 0 ? HexFormat.ToSpacedHex(value.Bytes) : "";
        SelectedFrameDatagramsText = value.IsEthercat
            ? (value.Datagrams.Count == 0
                ? "（无数据报）"
                : string.Join("\n", value.Datagrams.Select(d => $"#{d.Index,2}  {d.Summary}")))
            : "（非 EtherCAT 以太网帧，无 EtherCAT 数据报）";
    }

    private void PersistAndRefresh(string prop, object value)
    {
        AppSettings s = _settings.Current;
        switch (prop)
        {
            case nameof(ShowEthercatOnly):
                s.FrameShowEthercatOnly = (bool)value;
                break;
            case nameof(SelectedDirectionOption):
                s.FrameDirectionFilter = (int)value;
                break;
            case nameof(SelectedCommandOption):
                s.FrameCommandFilter = (string)value;
                break;
        }

        _settings.Save();
        RebuildFromService();
    }

    [RelayCommand(CanExecute = nameof(CanStartMonitoring))]
    private void StartMonitoring()
    {
        _capture.SetMonitoring(true);
        IsMonitoring = true;
        _log.Append(AppLogLevel.Info, "开始监控 TX/RX 报文（SOEM 底层抓帧钩子已启用）");
        UpdateStatus();
        StartMonitoringCommand.NotifyCanExecuteChanged();
        PauseMonitoringCommand.NotifyCanExecuteChanged();
    }

    private bool CanStartMonitoring() => !IsMonitoring;

    [RelayCommand(CanExecute = nameof(CanPauseMonitoring))]
    private void PauseMonitoring()
    {
        _capture.SetMonitoring(false);
        IsMonitoring = false;
        _log.Append(AppLogLevel.Info, "已暂停报文监控（缓存中的报文保留，可继续筛选与导出）");
        RefreshNow();
        UpdateStatus();
        StartMonitoringCommand.NotifyCanExecuteChanged();
        PauseMonitoringCommand.NotifyCanExecuteChanged();
    }

    private bool CanPauseMonitoring() => IsMonitoring;

    [RelayCommand]
    private void ClearFrames()
    {
        _capture.Clear();
        _clearVersion = _capture.ClearVersion;
        _lastSequence = 0;
        _droppedTotal = 0;
        DisplayFrames.ReplaceAll(_empty);
        SelectedFrame = null;
        UpdateStatus();
        ExportPcapCommand.NotifyCanExecuteChanged();
        _log.Append(AppLogLevel.Info, "已清空报文缓存");
    }

    [RelayCommand]
    private void ApplyMaxRetained()
    {
        if (!int.TryParse(MaxRetainedText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value is < 100 or > 100000)
        {
            RetainedLimitHintText = "保留条数需为 100 ~ 100000 的整数（输入无效，未应用）";
            _log.Append(AppLogLevel.Warn, $"报文保留条数输入无效：{MaxRetainedText}");
            return;
        }

        _capture.MaxRetained = value;
        _settings.Current.FrameMaxRetained = value;
        _settings.Save();
        MaxRetainedText = value.ToString(CultureInfo.InvariantCulture);
        RetainedLimitHintText = $"已应用：最多保留 {value} 条报文（已写入设置）";
        _log.Append(AppLogLevel.Info, $"报文保留上限已设置为 {value} 条");
        RefreshNow();
    }

    [RelayCommand(CanExecute = nameof(CanExportPcap))]
    private async Task ExportPcapAsync()
    {
        if (IsExporting)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "导出 PCAP 报文文件",
            Filter = "PCAP 抓包文件 (*.pcap)|*.pcap|所有文件 (*.*)|*.*",
            DefaultExt = ".pcap",
            AddExtension = true,
            FileName = $"ecat-capture-{DateTime.Now:yyyyMMdd-HHmmss}.pcap"
        };
        if (dialog.ShowDialog(Application.Current?.MainWindow) != true)
        {
            return;
        }

        string path = dialog.FileName;
        IsExporting = true;
        ExportStatusText = "正在导出…";
        try
        {
            int count = 0;
            string exportError = "";
            await Task.Run(() =>
            {
                count = _capture.ExportPcap(path, out exportError);
            });
            if (count > 0)
            {
                ExportStatusText = $"已导出 {count} 帧 → {path}";
                _log.Append(AppLogLevel.Info, $"PCAP 导出成功：{count} 帧 → {path}");
            }
            else
            {
                string reason = string.IsNullOrWhiteSpace(exportError) ? "没有可导出的报文或写入失败" : exportError;
                ExportStatusText = "导出失败：" + reason;
                _log.Append(AppLogLevel.Error, $"PCAP 导出失败（{path}）：{reason}");
            }
        }
        catch (Exception ex)
        {
            ExportStatusText = "导出异常：" + ex.Message;
            _log.Append(AppLogLevel.Error, "PCAP 导出异常：" + ex.Message);
        }
        finally
        {
            IsExporting = false;
            ExportPcapCommand.NotifyCanExecuteChanged();
        }
    }

    private bool CanExportPcap() => !IsExporting && _capture.RetainedCount > 0;

    private void EnsureTimer()
    {
        if (_timer is not null)
        {
            return;
        }

        _timer = new Timer(_ => OnTimerTick(), null, 150, 150);
    }

    private void OnTimerTick()
    {
        if (Interlocked.Exchange(ref _tickBusy, 1) == 1)
        {
            return;
        }

        bool handedOff = false;
        try
        {
            long version = _capture.ClearVersion;
            FrameCaptureDelta probe = _capture.Pull(_lastSequence);
            bool versionChanged = version != _clearVersion;
            if (!versionChanged && probe.Frames.Count == 0 && probe.LastAssignedSequence == _lastSequence)
            {
                return;
            }

            Application? app = Application.Current;
            if (app is null)
            {
                return;
            }

            handedOff = true;
            app.Dispatcher.BeginInvoke(() =>
            {
                try
                {
                    _ = ApplyPullOnUi();
                }
                finally
                {
                    Interlocked.Exchange(ref _tickBusy, 0);
                }
            });
        }
        catch (Exception)
        {
            handedOff = false;
        }
        finally
        {
            if (!handedOff)
            {
                Interlocked.Exchange(ref _tickBusy, 0);
            }
        }
    }

    private bool ApplyPullOnUi()
    {
        long version = _capture.ClearVersion;
        if (version != _clearVersion)
        {
            _clearVersion = version;
            _lastSequence = 0;
            SelectedFrame = null;
            DisplayFrames.ReplaceAll(_empty);
        }

        FrameCaptureDelta delta = _capture.Pull(_lastSequence);
        _droppedTotal = delta.DroppedTotal;
        if (delta.Frames.Count == 0 && delta.LastAssignedSequence == _lastSequence)
        {
            UpdateStatus();
            return false;
        }

        _lastSequence = delta.LastAssignedSequence;
        RebuildFromService();
        return true;
    }

    private void RefreshNow()
    {
        try
        {
            _ = ApplyPullOnUi();
        }
        catch (Exception ex)
        {
            _log.Append(AppLogLevel.Debug, "刷新报文列表失败：" + ex.Message);
        }
    }

    private void RebuildFromService()
    {
        IReadOnlyList<EcatFrameRecord> all = _capture.GetAll();
        if (all.Count > 0 && all[^1].Sequence > _lastSequence)
        {
            _lastSequence = all[^1].Sequence;
        }

        var filtered = new List<EcatFrameRecord>(all.Count);
        foreach (EcatFrameRecord frame in all)
        {
            if (Matches(frame))
            {
                filtered.Add(frame);
            }
        }

        DisplayFrames.ReplaceAll(filtered);
        if (SelectedFrame is not null && !filtered.Contains(SelectedFrame))
        {
            // 保留详情文本，仅当缓存清空时已在清空逻辑里取消选择
        }

        UpdateStatus();
        ExportPcapCommand.NotifyCanExecuteChanged();
    }

    private void UpdateStatus()
    {
        StatusText = $"监控：{(IsMonitoring ? "运行中" : "已暂停")}  ｜  显示 {DisplayFrames.Count} 条  ｜  缓存 {_capture.RetainedCount} 条  ｜  溢出丢弃 {_droppedTotal} 条";
    }

    private bool Matches(EcatFrameRecord frame)
    {
        if (ShowEthercatOnly && !frame.IsEthercat)
        {
            return false;
        }

        int dir = SelectedDirectionOption?.Value ?? 0;
        if (dir == 1 && !frame.IsTx)
        {
            return false;
        }

        if (dir == 2 && !frame.IsRx)
        {
            return false;
        }

        string cmd = SelectedCommandOption ?? "全部";
        if (cmd != "全部")
        {
            if (!frame.IsEthercat || !frame.Datagrams.Any(d => d.CommandName == cmd))
            {
                return false;
            }
        }

        return true;
    }
}