namespace EcatTest.Core.Models;

/// <summary>通用 NPF 网卡信息（由原生桥接枚举 + Windows 网络接口补充友好名称/状态）。</summary>
public sealed class EcatAdapterInfo
{
    public string Name { get; init; } = "";

    public string Description { get; init; } = "";

    public string FriendlyName { get; init; } = "";

    public string GuidText { get; init; } = "";

    public string TypeText { get; init; } = "未知";

    public bool IsPhysical { get; init; }

    public string LinkStateText { get; init; } = "未知";

    public bool IsUp => LinkStateText == "已连接";

    public string MacAddress { get; init; } = "—";

    public string DisplayText => $"{FriendlyName}  ·  {TypeText}  ·  {LinkStateText}";

    public string ToolTipText =>
        $"名称：{FriendlyName}\n类型：{TypeText}\n链路：{LinkStateText}\nMAC：{MacAddress}\n描述：{Description}\nNPF：{Name}";
}

public sealed class EcatAdapterOption
{
    public string Name { get; init; } = "";

    public string Description { get; init; } = "";

    public string FriendlyName { get; init; } = "";

    public string TypeText { get; init; } = "";

    public string LinkStateText { get; init; } = "";

    public string DisplayText => $"{FriendlyName}  ·  {TypeText}  ·  {LinkStateText}";
}