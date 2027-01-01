namespace NetPortDebug.Core.Models;

public enum AppThemeMode
{
    System,
    Light,
    Dark
}

public enum AppPage
{
    GenericDebug,
    Modbus,
    S7,
    Omron,
    Mc,
    EtherNetIp,
    OpcUa,
    Mqtt,
    Ads,
    Bacnet,
    Snmp,
    HttpWebSocket,
    FrameMonitor,
    Logs,
    About
}

public enum ConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Disconnecting,
    Faulted
}

public static class ConnectionStateExtensions
{
    public static string ToDisplayText(this ConnectionState state) => state switch
    {
        ConnectionState.Connected => "已连接",
        ConnectionState.Connecting => "连接中",
        ConnectionState.Disconnecting => "断开中",
        ConnectionState.Faulted => "连接失败",
        _ => "未连接"
    };
}

public enum FrameDirection
{
    Send,
    Receive,
    Info
}

public sealed class FrameRecord
{
    public long Seq { get; init; }
    public DateTime Timestamp { get; init; }
    public string TimeText => Timestamp.ToString("HH:mm:ss.fff");
    public string Protocol { get; init; } = string.Empty;

    /// <summary>所属调试会话实例标识（例如 M1、G2），为空表示公共/全局信息。</summary>
    public string Instance { get; init; } = string.Empty;

    public string ProtocolDisplay => string.IsNullOrEmpty(Instance) ? Protocol : $"{Protocol}·{Instance}";

    public FrameDirection Direction { get; init; }
    public string DirectionText => Direction switch
    {
        FrameDirection.Send => "TX",
        FrameDirection.Receive => "RX",
        _ => "INFO"
    };
    public string Remote { get; init; } = string.Empty;
    public int Length { get; init; }
    public string Hex { get; init; } = string.Empty;
    public string Ascii { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public bool IsError { get; init; }
    public string DisplayText => string.IsNullOrEmpty(Hex)
        ? $"{TimeText}  {DirectionText,-4} {ProtocolDisplay,-12} {Summary}"
        : $"{TimeText}  {DirectionText,-4} {ProtocolDisplay,-12} {Length,4} B  {Hex}";
}

public sealed class ThemeOption
{
    public ThemeOption(string displayName, AppThemeMode mode)
    {
        DisplayName = displayName;
        Mode = mode;
    }

    public string DisplayName { get; }
    public AppThemeMode Mode { get; }
}

public sealed class LogFilterPresetOption
{
    public LogFilterPresetOption(string name, bool debug, bool info, bool warn, bool error, bool isCustom = false)
    {
        Name = name;
        Debug = debug;
        Info = info;
        Warn = warn;
        Error = error;
        IsCustom = isCustom;
    }

    public string Name { get; }
    public bool Debug { get; }
    public bool Info { get; }
    public bool Warn { get; }
    public bool Error { get; }
    public bool IsCustom { get; }
}

public sealed class OptionItem<T>
{
    public OptionItem(string displayName, T value)
    {
        DisplayName = displayName;
        Value = value;
    }

    public string DisplayName { get; }
    public T Value { get; }
    public override string ToString() => DisplayName;
}
