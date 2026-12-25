using System.Collections.ObjectModel;
using System.ComponentModel;
using EcatTest.Core.Models;

namespace EcatTest.Services;

/// <summary>全局会话状态（适配器选择、从站列表、总线/周期状态），供各页面共享。</summary>
public interface IEcatSessionService : INotifyPropertyChanged
{
    ObservableCollection<EcatAdapterInfo> Adapters { get; }

    EcatAdapterInfo? SelectedAdapter { get; set; }

    ObservableCollection<EcatSlaveInfo> Slaves { get; }

    EcatSlaveInfo? SelectedSlave { get; set; }

    bool IsMasterOpen { get; set; }

    bool IsCyclicRunning { get; set; }

    long CycleUs { get; set; }

    EcatPdoInfo? PdoInfo { get; set; }

    string MasterStateText { get; set; }

    int SlaveCount { get; }

    void ReplaceSlaves(IEnumerable<EcatSlaveInfo> slaves);

    void MergeNativeSlaves(IEnumerable<EcatSlaveInfo> nativeSlaves);

    void ClearSlaves();
}