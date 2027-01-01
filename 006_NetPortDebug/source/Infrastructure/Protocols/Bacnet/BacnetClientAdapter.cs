using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Sockets;
using System.IO.BACnet;

using NetPortDebug.Services;
using NetPortDebug.Services.Protocols.Bacnet;

namespace NetPortDebug.Infrastructure.Protocols.Bacnet;

/// <summary>
/// BACnet/IP 适配器（BACnet 4.0.0，命名空间 System.IO.BACnet）。
/// 第三方协议库引用仅集中在本目录；负责本地网卡/端口绑定、Who-Is 发现、属性读写，
/// 并把库异常翻译为中文“原因 + 修复建议”。异步请求使用库自带 Async API 与取消令牌包裹。
/// </summary>
public sealed class BacnetClientAdapter : IBacnetService
{
    private readonly ConcurrentDictionary<uint, BacnetDeviceInfo> _discovered = new();
    private BacnetClient? _client;
    private BacnetIpUdpProtocolTransport? _transport;
    private bool _disposed;

    /// <summary>底层传输层是否就绪。</summary>
    public bool IsConnected { get; private set; }

    /// <summary>本地绑定端点文本（日志/帧记录用）。</summary>
    public string RemoteEndpoint { get; private set; } = string.Empty;

    static BacnetClientAdapter()
    {
        ObjectTypeOptions = new[]
        {
            new BacnetNamedOption("Analog Input（模拟量输入）", (int)BacnetObjectTypes.OBJECT_ANALOG_INPUT),
            new BacnetNamedOption("Analog Output（模拟量输出）", (int)BacnetObjectTypes.OBJECT_ANALOG_OUTPUT),
            new BacnetNamedOption("Analog Value（模拟量值）", (int)BacnetObjectTypes.OBJECT_ANALOG_VALUE),
            new BacnetNamedOption("Binary Input（数字量输入）", (int)BacnetObjectTypes.OBJECT_BINARY_INPUT),
            new BacnetNamedOption("Binary Output（数字量输出）", (int)BacnetObjectTypes.OBJECT_BINARY_OUTPUT),
            new BacnetNamedOption("Binary Value（数字量值）", (int)BacnetObjectTypes.OBJECT_BINARY_VALUE),
            new BacnetNamedOption("Multi-state Input（多状态输入）", (int)BacnetObjectTypes.OBJECT_MULTI_STATE_INPUT),
            new BacnetNamedOption("Multi-state Output（多状态输出）", (int)BacnetObjectTypes.OBJECT_MULTI_STATE_OUTPUT),
            new BacnetNamedOption("Multi-state Value（多状态值）", (int)BacnetObjectTypes.OBJECT_MULTI_STATE_VALUE),
            new BacnetNamedOption("Device（设备）", (int)BacnetObjectTypes.OBJECT_DEVICE),
            new BacnetNamedOption("Calendar（日历）", (int)BacnetObjectTypes.OBJECT_CALENDAR),
            new BacnetNamedOption("Schedule（日程）", (int)BacnetObjectTypes.OBJECT_SCHEDULE)
        };

        PropertyOptions = new[]
        {
            new BacnetNamedOption("Present_Value（当前值）", (int)BacnetPropertyIds.PROP_PRESENT_VALUE),
            new BacnetNamedOption("Object_Name（对象名称）", (int)BacnetPropertyIds.PROP_OBJECT_NAME),
            new BacnetNamedOption("Description（描述）", (int)BacnetPropertyIds.PROP_DESCRIPTION),
            new BacnetNamedOption("Units（工程单位）", (int)BacnetPropertyIds.PROP_UNITS),
            new BacnetNamedOption("Relinquish_Default（释放默认值）", (int)BacnetPropertyIds.PROP_RELINQUISH_DEFAULT),
            new BacnetNamedOption("Out_Of_Service（退出服务）", (int)BacnetPropertyIds.PROP_OUT_OF_SERVICE),
            new BacnetNamedOption("Status_Flags（状态标志）", (int)BacnetPropertyIds.PROP_STATUS_FLAGS),
            new BacnetNamedOption("Event_State（事件状态）", (int)BacnetPropertyIds.PROP_EVENT_STATE),
            new BacnetNamedOption("Object_Identifier（对象标识）", (int)BacnetPropertyIds.PROP_OBJECT_IDENTIFIER),
            new BacnetNamedOption("Object_Type（对象类型）", (int)BacnetPropertyIds.PROP_OBJECT_TYPE),
            new BacnetNamedOption("Model_Name（型号）", (int)BacnetPropertyIds.PROP_MODEL_NAME),
            new BacnetNamedOption("Vendor_Name（厂商名称）", (int)BacnetPropertyIds.PROP_VENDOR_NAME),
            new BacnetNamedOption("Vendor_Identifier（厂商 ID）", (int)BacnetPropertyIds.PROP_VENDOR_IDENTIFIER),
            new BacnetNamedOption("System_Status（系统状态）", (int)BacnetPropertyIds.PROP_SYSTEM_STATUS),
            new BacnetNamedOption("Max_APDU_Length_Accepted（最大 APDU）", (int)BacnetPropertyIds.PROP_MAX_APDU_LENGTH_ACCEPTED)
        };
    }

    /// <summary>对象类型下拉选项。</summary>
    public static IReadOnlyList<BacnetNamedOption> ObjectTypeOptions { get; }

    /// <summary>常用属性下拉选项。</summary>
    public static IReadOnlyList<BacnetNamedOption> PropertyOptions { get; }

    /// <summary>绑定本地网卡与 UDP 端口，启动 BACnet/IP 传输层。失败抛出带中文说明的异常。</summary>
    public Task ConnectAsync(string localIp, int port, int timeoutMs, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(localIp))
        {
            throw new ArgumentException("请选择用于绑定的本地网卡 IP。");
        }

        if (port is < 1 or > 65535)
        {
            throw new ArgumentException("本地 UDP 端口必须是 1–65535 之间的整数（BACnet 默认 47808）。");
        }

        try
        {
            _transport = new BacnetIpUdpProtocolTransport(
                port,
                useExclusivePort: true,
                dontFragment: true,
                localEndpointIp: localIp,
                maxApdu: BacnetMaxAdpu.MAX_APDU1024);
            _client = new BacnetClient(_transport, timeout: timeoutMs, retries: 2);
            _client.OnIam += HandleIam;
            _client.Start();
            IsConnected = true;
            RemoteEndpoint = $"{localIp}:{port}";
            return Task.CompletedTask;
        }
        catch (Exception ex)
        {
            Cleanup();
            throw new InvalidOperationException(TranslateConnect(ex, localIp, port), ex);
        }
    }

    /// <summary>广播 Who-Is，在 <paramref name="waitMs"/> 内收集 I-Am 响应，返回发现到的设备列表。</summary>
    public async Task<IReadOnlyList<BacnetDeviceInfo>> DiscoverAsync(int? lowLimit, int? highLimit, int waitMs, CancellationToken ct)
    {
        BacnetClient client = EnsureConnected();
        _discovered.Clear();

        try
        {
            if (lowLimit.HasValue || highLimit.HasValue)
            {
                client.WhoIs(lowLimit ?? 0, highLimit ?? int.MaxValue);
            }
            else
            {
                client.WhoIs();
            }

            await Task.Delay(waitMs, ct);
        }
        catch (OperationCanceledException)
        {
            // 发现被取消，按已收集结果返回
        }

        return _discovered.Values.OrderBy(d => d.DeviceId).ToList();
    }

    /// <summary>读取指定对象属性。</summary>
    public async Task<BacnetReadResult> ReadAsync(BacnetDeviceInfo device, BacnetObjectRef obj, int propertyId, CancellationToken ct)
    {
        BacnetClient client = EnsureConnected();
        ArgumentNullException.ThrowIfNull(device);

        try
        {
            var address = new BacnetAddress(BacnetAddressTypes.IP, device.AddressText);
            var objectId = new BacnetObjectId((BacnetObjectTypes)obj.ObjectType, obj.Instance);
            IList<BacnetValue> values = await client.ReadPropertyAsync(
                address,
                objectId,
                (BacnetPropertyIds)propertyId,
                cancellationToken: ct);
            return FormatResult(values);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(TranslateIo(ex, "读取"), ex);
        }
    }

    /// <summary>写入指定对象属性。</summary>
    public async Task WriteAsync(BacnetDeviceInfo device, BacnetObjectRef obj, int propertyId, string valueText, CancellationToken ct)
    {
        BacnetClient client = EnsureConnected();
        ArgumentNullException.ThrowIfNull(device);

        BacnetValue value = BuildWriteValue(obj.ObjectType, propertyId, valueText);
        try
        {
            var address = new BacnetAddress(BacnetAddressTypes.IP, device.AddressText);
            var objectId = new BacnetObjectId((BacnetObjectTypes)obj.ObjectType, obj.Instance);
            await client.WritePropertyAsync(
                address,
                objectId,
                (BacnetPropertyIds)propertyId,
                new[] { value },
                cancellationToken: ct);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(TranslateIo(ex, "写入"), ex);
        }
    }

    /// <summary>断开并释放底层传输层。</summary>
    public void Disconnect()
    {
        Cleanup();
        IsConnected = false;
        RemoteEndpoint = string.Empty;
    }

    private void HandleIam(BacnetClient sender, BacnetAddress adr, uint deviceId, uint maxApdu,
        BacnetSegmentations segmentation, ushort vendorId)
    {
        (string ip, int port) = SplitAddress(adr.ToString());
        _discovered[deviceId] = new BacnetDeviceInfo(deviceId, ip, port, vendorId, maxApdu, adr.ToString());
    }

    private BacnetClient EnsureConnected()
    {
        return _client ?? throw new InvalidOperationException("当前未连接 BACnet/IP 传输层，请先点击“连接”。");
    }

    private static BacnetReadResult FormatResult(IList<BacnetValue>? values)
    {
        if (values is null || values.Count == 0)
        {
            return new BacnetReadResult("（无值）", string.Empty, "成功");
        }

        string typeText = string.Join(" / ", values
            .Select(v => v.Tag.ToString().Replace("BACNET_APPLICATION_TAG_", string.Empty))
            .Distinct());
        string valueText = string.Join("; ", values.Select(v => v.ToString()));
        return new BacnetReadResult(valueText, typeText, "成功");
    }

    private static BacnetValue BuildWriteValue(int objectType, int propertyId, string text)
    {
        string raw = (text ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            throw new FormatException("请输入要写入的值。");
        }

        bool analog = objectType is (int)BacnetObjectTypes.OBJECT_ANALOG_INPUT
            or (int)BacnetObjectTypes.OBJECT_ANALOG_OUTPUT
            or (int)BacnetObjectTypes.OBJECT_ANALOG_VALUE;
        bool binary = objectType is (int)BacnetObjectTypes.OBJECT_BINARY_INPUT
            or (int)BacnetObjectTypes.OBJECT_BINARY_OUTPUT
            or (int)BacnetObjectTypes.OBJECT_BINARY_VALUE;
        bool multiState = objectType is (int)BacnetObjectTypes.OBJECT_MULTI_STATE_INPUT
            or (int)BacnetObjectTypes.OBJECT_MULTI_STATE_OUTPUT
            or (int)BacnetObjectTypes.OBJECT_MULTI_STATE_VALUE;

        // 字符串类属性
        if (propertyId is
            (int)BacnetPropertyIds.PROP_OBJECT_NAME
            or (int)BacnetPropertyIds.PROP_DESCRIPTION
            or (int)BacnetPropertyIds.PROP_ACTIVE_TEXT
            or (int)BacnetPropertyIds.PROP_INACTIVE_TEXT
            or (int)BacnetPropertyIds.PROP_STATE_TEXT
            or (int)BacnetPropertyIds.PROP_LOCATION
            or (int)BacnetPropertyIds.PROP_MODEL_NAME
            or (int)BacnetPropertyIds.PROP_VENDOR_NAME
            or (int)BacnetPropertyIds.PROP_PROFILE_NAME)
        {
            return new BacnetValue(BacnetApplicationTags.BACNET_APPLICATION_TAG_CHARACTER_STRING, raw);
        }

        // 布尔类属性
        if (propertyId is
            (int)BacnetPropertyIds.PROP_OUT_OF_SERVICE
            or (int)BacnetPropertyIds.PROP_READ_ONLY
            or (int)BacnetPropertyIds.PROP_ENABLE
            or (int)BacnetPropertyIds.PROP_POLARITY)
        {
            return new BacnetValue(BacnetApplicationTags.BACNET_APPLICATION_TAG_BOOLEAN, ParseBool(raw));
        }

        if (binary)
        {
            return new BacnetValue(BacnetApplicationTags.BACNET_APPLICATION_TAG_BOOLEAN, ParseBool(raw));
        }

        if (multiState)
        {
            if (!uint.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint state))
            {
                throw new FormatException($"多状态值应为非负整数状态号，“{raw}”无法解析。");
            }

            return new BacnetValue(BacnetApplicationTags.BACNET_APPLICATION_TAG_ENUMERATED, state);
        }

        if (analog)
        {
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
            {
                throw new FormatException($"模拟量应为数值，“{raw}”无法解析。");
            }

            return new BacnetValue(BacnetApplicationTags.BACNET_APPLICATION_TAG_REAL, (float)d);
        }

        // 兜底：布尔 → 无符号整数 → 浮点 → 字符串
        if (TryParseBool(raw, out bool boolValue))
        {
            return new BacnetValue(BacnetApplicationTags.BACNET_APPLICATION_TAG_BOOLEAN, boolValue);
        }

        if (uint.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint u))
        {
            return new BacnetValue(BacnetApplicationTags.BACNET_APPLICATION_TAG_UNSIGNED_INT, u);
        }

        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double dd))
        {
            return new BacnetValue(BacnetApplicationTags.BACNET_APPLICATION_TAG_REAL, (float)dd);
        }

        return new BacnetValue(BacnetApplicationTags.BACNET_APPLICATION_TAG_CHARACTER_STRING, raw);
    }

    private static bool ParseBool(string raw)
    {
        if (!TryParseBool(raw, out bool value))
        {
            throw new FormatException($"开关量应为 True/False、1/0 或 On/Off，“{raw}”无法解析。");
        }

        return value;
    }

    private static bool TryParseBool(string raw, out bool value)
    {
        switch (raw.ToLowerInvariant())
        {
            case "true":
            case "1":
            case "on":
            case "yes":
            case "active":
                value = true;
                return true;
            case "false":
            case "0":
            case "off":
            case "no":
            case "inactive":
                value = false;
                return true;
            default:
                value = false;
                return false;
        }
    }

    private static (string Ip, int Port) SplitAddress(string addressText)
    {
        if (string.IsNullOrWhiteSpace(addressText))
        {
            return (string.Empty, 47808);
        }

        int idx = addressText.LastIndexOf(':');
        if (idx < 0)
        {
            return (addressText.Trim(), 47808);
        }

        string ip = addressText[..idx].Trim();
        string portText = addressText[(idx + 1)..].Trim();
        int port = int.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) ? p : 47808;
        return (ip, port);
    }

    private static string TranslateConnect(Exception ex, string localIp, int port)
    {
        if (ex is SocketException se)
        {
            if (se.SocketErrorCode is SocketError.AddressAlreadyInUse)
            {
                return $"本地 UDP 端口 {port} 已被占用：可能有其他 BACnet 软件正在运行。请关闭后重试，或更换本地端口。";
            }

            return $"绑定本地网卡 {localIp} 失败：{se.Message}。请确认所选网卡与目标设备处于同一网段、网线与防火墙正常。";
        }

        if (ex.Message.Contains("multiple", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("candidate", StringComparison.OrdinalIgnoreCase))
        {
            return $"检测到多个可用网卡，库要求显式指定绑定 IP：{ex.Message}。请在连接参数中选择与目标设备同一网段的本地网卡 IP。";
        }

        return $"绑定本地 {localIp}:{port} 失败：{ex.Message}。请核对网卡 IP、端口占用与防火墙设置。";
    }

    private static string TranslateIo(Exception ex, string action)
    {
        if (ex is OperationCanceledException or TimeoutException)
        {
            return $"{action}超时：设备未在规定时间内响应。请检查设备在线状态、网络连通性、防火墙与 BACnet UDP 端口（默认 47808）。";
        }

        if (ex is SocketException se)
        {
            return $"{action}失败：网络异常（{se.Message}），请检查网卡、网线与设备供电。";
        }

        if (ex is FormatException fe)
        {
            return fe.Message;
        }

        return $"{action}失败：{ex.Message}。常见原因：对象或属性不存在、设备拒绝读写权限、对象类型/属性号或数据类型不匹配。";
    }

    private void Cleanup()
    {
        BacnetClient? client = _client;
        _client = null;
        BacnetIpUdpProtocolTransport? transport = _transport;
        _transport = null;

        if (client is not null)
        {
            try
            {
                client.OnIam -= HandleIam;
                client.Dispose();
            }
            catch
            {
                // 释放异常忽略
            }
        }

        if (transport is not null)
        {
            try
            {
                transport.Dispose();
            }
            catch
            {
                // 释放异常忽略
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Cleanup();
    }

    IReadOnlyList<BacnetNamedOption> IBacnetService.ObjectTypeOptions => ObjectTypeOptions;

    IReadOnlyList<BacnetNamedOption> IBacnetService.PropertyOptions => PropertyOptions;}
