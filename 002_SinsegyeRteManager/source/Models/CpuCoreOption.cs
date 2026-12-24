using CommunityToolkit.Mvvm.ComponentModel;

namespace SinsegyeRteManager.Models;

/// <summary>
/// CPU 核心列表中可勾选的一项：Index 为逻辑核号，IsRealtime 表示是否设为实时核（isolcpus）。
/// </summary>
public sealed partial class CpuCoreOption : ObservableObject
{
    public CpuCoreOption(int index, bool isRealtime = false)
    {
        Index = index;
        _isRealtime = isRealtime;
    }

    public int Index { get; }

    public string Label => "CPU " + Index;

    [ObservableProperty]
    private bool _isRealtime;
}