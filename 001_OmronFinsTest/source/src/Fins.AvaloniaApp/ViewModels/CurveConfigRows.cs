using Fins.Core.Curves;

namespace Fins.AvaloniaApp.ViewModels;

/// <summary>实时曲线“添加变量”下拉中的一项：variables 中的变量名 + 数组元素下标。</summary>
public sealed class CurveTagChoice
{
    public string TagName { get; init; } = string.Empty;

    public int ElementIndex { get; init; }

    public string DefaultLabel { get; init; } = string.Empty;

    public string DefaultFormat { get; init; } = "0.###";

    public string DisplayText { get; init; } = string.Empty;
}

/// <summary>实时曲线子图选择项（固定 4 个子图，标题来自 curve.json）。</summary>
public sealed class CurveSlotChoice
{
    public int Index { get; init; }

    public string DisplayText { get; init; } = string.Empty;
}

/// <summary>当前轴已配置的监控变量行（界面可选中删除）。</summary>
public sealed class CurveSeriesRowViewModel
{
    public string AxisPrefix { get; init; } = string.Empty;

    public int SlotIndex { get; init; }

    public CurveSeriesConfig Series { get; init; } = new();

    public string DisplayText { get; init; } = string.Empty;
}