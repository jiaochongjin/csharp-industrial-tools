using System.Windows;
using EcatTest.Core.Models;
using EcatTest.Services;

namespace EcatTest.Infrastructure;

public sealed class EcatSessionService : ObservableObjectBase, IEcatSessionService
{
    private EcatAdapterInfo? _selectedAdapter;
    private EcatSlaveInfo? _selectedSlave;
    private bool _isMasterOpen;
    private bool _isCyclicRunning;
    private long _cycleUs = 1000;
    private EcatPdoInfo? _pdoInfo;
    private string _masterStateText = "未打开（请选择网口后扫描）";

    public System.Collections.ObjectModel.ObservableCollection<EcatAdapterInfo> Adapters { get; } = [];

    public EcatAdapterInfo? SelectedAdapter
    {
        get => _selectedAdapter;
        set => SetProperty(ref _selectedAdapter, value);
    }

    public System.Collections.ObjectModel.ObservableCollection<EcatSlaveInfo> Slaves { get; } = [];

    public EcatSlaveInfo? SelectedSlave
    {
        get => _selectedSlave;
        set => SetProperty(ref _selectedSlave, value);
    }

    public bool IsMasterOpen
    {
        get => _isMasterOpen;
        set
        {
            if (SetProperty(ref _isMasterOpen, value))
            {
                OnPropertyChanged(nameof(CanEditAdapter));
            }
        }
    }

    public bool IsCyclicRunning
    {
        get => _isCyclicRunning;
        set
        {
            if (SetProperty(ref _isCyclicRunning, value))
            {
                OnPropertyChanged(nameof(CanEditAdapter));
            }
        }
    }

    public long CycleUs
    {
        get => _cycleUs;
        set => SetProperty(ref _cycleUs, value);
    }

    public EcatPdoInfo? PdoInfo
    {
        get => _pdoInfo;
        set => SetProperty(ref _pdoInfo, value);
    }

    public string MasterStateText
    {
        get => _masterStateText;
        set => SetProperty(ref _masterStateText, value);
    }

    public int SlaveCount => Slaves.Count;

    public bool CanEditAdapter => !IsMasterOpen && !IsCyclicRunning;

    public void ReplaceSlaves(IEnumerable<EcatSlaveInfo> slaves)
    {
        Slaves.Clear();
        foreach (EcatSlaveInfo slave in slaves)
        {
            Slaves.Add(slave);
        }

        SelectedSlave = Slaves.FirstOrDefault();
        OnPropertyChanged(nameof(SlaveCount));
    }

    public void MergeNativeSlaves(IEnumerable<EcatSlaveInfo> nativeSlaves)
    {
        foreach (EcatSlaveInfo native in nativeSlaves)
        {
            EcatSlaveInfo? existing = Slaves.FirstOrDefault(s => s.Index == native.Index);
            if (existing is null)
            {
                continue;
            }

            existing.State = native.State;
            existing.AlStatusCode = native.AlStatusCode;
            existing.DcActive = native.DcActive;
            existing.OutputOffset = native.OutputOffset;
            existing.InputOffset = native.InputOffset;
            existing.OutputBits = native.OutputBits;
            existing.InputBits = native.InputBits;
        }
    }

    public void ClearSlaves()
    {
        Slaves.Clear();
        SelectedSlave = null;
        OnPropertyChanged(nameof(SlaveCount));
    }
}

/// <summary>轻量 INotifyPropertyChanged 基类（避免会话服务依赖 MVVM 工具包）。</summary>
public abstract class ObservableObjectBase : System.ComponentModel.INotifyPropertyChanged
{
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
    }
}