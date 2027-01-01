using System.Globalization;
using NetPortDebug.Core.Codecs;
using TwinCAT.Ads;
using TwinCAT.Ads.TypeSystem;
using TwinCAT.TypeSystem;

using NetPortDebug.Services;
using NetPortDebug.Services.Protocols.Ads;

namespace NetPortDebug.Infrastructure.Protocols.Ads;

/// <summary>
/// Beckhoff TwinCAT ADS 适配器（Beckhoff.TwinCAT.Ads 8.0.123）。
/// 第三方协议库引用仅集中在本目录：负责连接/断开、符号与按地址读写、状态读取，
/// 并把库异常翻译成中文“原因 + 修复建议”。异步 API 直接配合取消令牌使用，超时由调用方 linked CTS 控制。
/// </summary>
public sealed class AdsClientAdapter : IAdsService
{
    private AdsClient? _client;
    private bool _disposed;

    /// <summary>底层连接是否已建立。</summary>
    public bool IsConnected => _client?.IsConnected ?? false;

    /// <summary>对端地址文本（日志/帧记录用）。</summary>
    public string RemoteEndpoint { get; private set; } = string.Empty;

    /// <summary>建立 ADS 连接。失败时抛出带中文说明的 <see cref="InvalidOperationException"/>。</summary>
    public async Task ConnectAsync(AdsConnectionParams parameters, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        var client = new AdsClient { Timeout = parameters.TimeoutMs };

        AmsNetId netId;
        try
        {
            netId = string.IsNullOrWhiteSpace(parameters.TargetNetId)
                ? AmsNetId.Local
                : AmsNetId.Parse(parameters.TargetNetId.Trim());
        }
        catch (Exception ex)
        {
            client.Dispose();
            throw new InvalidOperationException(
                $"目标 AMS NetId 格式无效：{ex.Message}。正确格式如 192.168.1.10.1.1，本机可填 127.0.0.1.1.1 或留空。", ex);
        }

        try
        {
            using var timeoutCts = new CancellationTokenSource(parameters.TimeoutMs);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
            await client.ConnectAsync(netId, parameters.Port, linked.Token);
        }
        catch (Exception ex)
        {
            client.Dispose();
            throw TranslateConnect(ex, parameters);
        }

        _client = client;
        RemoteEndpoint = $"{netId}:{parameters.Port}";
    }

    /// <summary>断开并释放底层连接。</summary>
    public async Task DisconnectAsync(CancellationToken ct)
    {
        AdsClient? client = _client;
        _client = null;
        RemoteEndpoint = string.Empty;
        if (client is null)
        {
            return;
        }

        try
        {
            await client.DisconnectAsync(ct);
        }
        catch
        {
            // 断开异常忽略
        }

        client.Dispose();
    }

    /// <summary>读取设备 ADS 状态（AdsState + DeviceState）。</summary>
    public async Task<AdsDeviceStateInfo> ReadDeviceStateAsync(CancellationToken ct)
    {
        AdsClient client = RequireConnected();
        ResultReadDeviceState result;
        try
        {
            result = await client.ReadStateAsync(ct);
        }
        catch (Exception ex)
        {
            throw TranslateIo(ex, "读取设备状态");
        }

        if (result.Failed)
        {
            throw new InvalidOperationException(TranslateAds(result.ErrorCode, "读取设备状态"));
        }

        StateInfo info = result.State;
        string adsState = MapAdsState(info.AdsState);
        string deviceState = info.DeviceState.ToString(CultureInfo.InvariantCulture);
        return new AdsDeviceStateInfo
        {
            AdsStateText = adsState,
            DeviceStateText = deviceState,
            IsRunning = info.AdsState == AdsState.Run,
            DisplayText = $"{adsState}（设备状态 {deviceState}）"
        };
    }

    /// <summary>按符号名读取：解析符号类型与长度，读取原始字节并显示值。</summary>
    public async Task<AdsReadResult> ReadSymbolAsync(string symbolName, CancellationToken ct)
    {
        AdsClient client = RequireConnected();
        string name = (symbolName ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            throw new ArgumentException("请输入符号名（如 MAIN.nCounter、GVL.bStart）。");
        }

        ResultValue<IAdsSymbol> symbolResult;
        try
        {
            symbolResult = await client.ReadSymbolAsync(name, ct);
        }
        catch (Exception ex)
        {
            throw TranslateIo(ex, "读取符号");
        }

        if (symbolResult.Failed || symbolResult.Value is null)
        {
            throw new InvalidOperationException(TranslateAds(symbolResult.ErrorCode,
                $"符号“{name}”不存在或尚未下载到 PLC。请核对符号路径（含程序名/命名空间前缀），确认 PLC 程序已下载且运行。"));
        }

        IAdsSymbol? symbol = symbolResult.Value;
        string typeName = (symbol as IInstance)?.TypeName ?? "未知";
        int byteSize = (symbol as IBitSize)?.ByteSize ?? 0;

        byte[] raw = Array.Empty<byte>();
        ResultHandle? handle = null;
        bool handleCreated = false;
        try
        {
            if (byteSize > 0)
            {
                handle = await client.CreateVariableHandleAsync(name, ct);
                if (handle.Failed)
                {
                    throw new InvalidOperationException(TranslateAds(handle.ErrorCode, "创建符号句柄"));
                }

                handleCreated = true;
                ResultReadBytes bytesResult = await client.ReadAsync(handle!.Handle, byteSize, ct);
                if (bytesResult.Failed)
                {
                    throw new InvalidOperationException(TranslateAds(bytesResult.ErrorCode, "读取符号原始数据"));
                }

                raw = bytesResult.Data.ToArray();
            }
        }
        finally
        {
            if (handleCreated)
            {
                try
                {
                    await client.DeleteVariableHandleAsync(handle!.Handle, ct);
                }
                catch
                {
                    // 句柄释放失败忽略
                }
            }
        }

        string valueText = raw.Length > 0
            ? ValueCodec.FormatTyped(raw, MapCodecType(typeName), littleEndian: true)
            : string.Empty;

        return new AdsReadResult
        {
            ValueText = valueText ?? string.Empty,
            TypeName = typeName,
            ByteSize = raw.Length,
            HexText = ValueCodec.ToHex(raw),
            RawBytes = raw
        };
    }

    /// <summary>按符号名写入：按解析到的类型把文本转为对应 .NET 值后写回。</summary>
    public async Task WriteSymbolAsync(string symbolName, string text, CancellationToken ct)
    {
        AdsClient client = RequireConnected();
        string name = (symbolName ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            throw new ArgumentException("请输入符号名（如 MAIN.nCounter、GVL.bStart）。");
        }

        string typeName = "String";
        try
        {
            ResultValue<IAdsSymbol> symbolResult = await client.ReadSymbolAsync(name, ct);
            if (!symbolResult.Failed && symbolResult.Value is not null)
            {
                typeName = (symbolResult.Value as IInstance)?.TypeName ?? "String";
            }
        }
        catch
        {
            // 类型解析失败时按字符串写入，交给库校验
        }

        object managedValue;
        try
        {
            managedValue = ConvertToManaged(typeName, text);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
        {
            throw new InvalidOperationException($"写入值“{text}”无法按类型 {typeName} 解析：{ex.Message}。请核对数据类型、数值范围与格式。", ex);
        }

        ResultWrite result;
        try
        {
            result = await client.WriteSymbolAsync(name, managedValue, ct);
        }
        catch (Exception ex)
        {
            throw TranslateIo(ex, "写入符号");
        }

        if (result.Failed)
        {
            throw new InvalidOperationException(TranslateAds(result.ErrorCode, "写入符号"));
        }
    }

    /// <summary>按索引组/偏移读取原始字节。</summary>
    public async Task<AdsReadResult> ReadByAddressAsync(uint group, uint offset, int size, PlcDataType codecType, CancellationToken ct)
    {
        AdsClient client = RequireConnected();
        if (size is < 1 or > 65536)
        {
            throw new ArgumentException("读取字节长度须在 1–65536 之间。");
        }

        ResultReadBytes result;
        try
        {
            result = await client.ReadAsync(group, offset, size, ct);
        }
        catch (Exception ex)
        {
            throw TranslateIo(ex, "按地址读取");
        }

        if (result.Failed)
        {
            throw new InvalidOperationException(TranslateAds(result.ErrorCode, "按地址读取"));
        }

        byte[] raw = result.Data.ToArray();
        return new AdsReadResult
        {
            ValueText = ValueCodec.FormatTyped(raw, codecType, littleEndian: true),
            TypeName = codecType.ToDisplayName(),
            ByteSize = raw.Length,
            HexText = ValueCodec.ToHex(raw),
            RawBytes = raw
        };
    }

    /// <summary>按索引组/偏移写入原始字节。</summary>
    public async Task WriteByAddressAsync(uint group, uint offset, byte[] data, CancellationToken ct)
    {
        AdsClient client = RequireConnected();
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length == 0)
        {
            throw new ArgumentException("写入数据为空。");
        }

        ResultWrite result;
        try
        {
            result = await client.WriteAsync(group, offset, data, ct);
        }
        catch (Exception ex)
        {
            throw TranslateIo(ex, "按地址写入");
        }

        if (result.Failed)
        {
            throw new InvalidOperationException(TranslateAds(result.ErrorCode, "按地址写入"));
        }
    }

    private AdsClient RequireConnected()
    {
        AdsClient? client = _client;
        if (client is null || !client.IsConnected)
        {
            throw new InvalidOperationException("当前未连接 ADS 设备。");
        }

        return client;
    }

    // ===== 类型映射 =====

    private static PlcDataType MapCodecType(string typeName)
    {
        switch (Normalize(typeName))
        {
            case "BOOL":
            case "BIT":
                return PlcDataType.Bool;
            case "BYTE":
            case "USINT":
            case "UINT8":
            case "SINT":
            case "INT8":
                return PlcDataType.Hex;
            case "WORD":
            case "UINT16":
                return PlcDataType.UInt16;
            case "INT":
            case "INT16":
                return PlcDataType.Int16;
            case "DWORD":
            case "UINT32":
                return PlcDataType.UInt32;
            case "DINT":
            case "INT32":
                return PlcDataType.Int32;
            case "LINT":
            case "INT64":
                return PlcDataType.Int64;
            case "ULINT":
            case "UINT64":
                return PlcDataType.UInt64;
            case "REAL":
            case "FLOAT":
                return PlcDataType.Float;
            case "LREAL":
            case "DOUBLE":
                return PlcDataType.Double;
            case "STRING":
            case "WSTRING":
            case "CHAR":
            case "WCHAR":
                return PlcDataType.String;
            default:
                return PlcDataType.Hex;
        }
    }

    private static object ConvertToManaged(string typeName, string text)
    {
        string value = (text ?? string.Empty).Trim();
        switch (Normalize(typeName))
        {
            case "BOOL":
            case "BIT":
                return ParseBool(value);
            case "BYTE":
            case "USINT":
            case "UINT8":
                return byte.Parse(value, CultureInfo.InvariantCulture);
            case "SINT":
            case "INT8":
                return sbyte.Parse(value, CultureInfo.InvariantCulture);
            case "WORD":
            case "UINT16":
                return ushort.Parse(value, CultureInfo.InvariantCulture);
            case "INT":
            case "INT16":
                return short.Parse(value, CultureInfo.InvariantCulture);
            case "DWORD":
            case "UINT32":
                return uint.Parse(value, CultureInfo.InvariantCulture);
            case "DINT":
            case "INT32":
                return int.Parse(value, CultureInfo.InvariantCulture);
            case "LINT":
            case "INT64":
                return long.Parse(value, CultureInfo.InvariantCulture);
            case "ULINT":
            case "UINT64":
                return ulong.Parse(value, CultureInfo.InvariantCulture);
            case "REAL":
            case "FLOAT":
                return float.Parse(value, CultureInfo.InvariantCulture);
            case "LREAL":
            case "DOUBLE":
                return double.Parse(value, CultureInfo.InvariantCulture);
            default:
                return value;
        }
    }

    private static bool ParseBool(string value) => value switch
    {
        "1" or "true" or "TRUE" or "True" or "ON" or "on" or "On" => true,
        "0" or "false" or "FALSE" or "False" or "OFF" or "off" or "Off" => false,
        _ => throw new FormatException($"无法把“{value}”解析为布尔值（可用 1/0、true/false、ON/OFF）。")
    };

    private static string Normalize(string? typeName) =>
        (typeName ?? string.Empty).Trim().ToUpperInvariant();

    // ===== 异常翻译 =====

    private static InvalidOperationException TranslateConnect(Exception ex, AdsConnectionParams p)
    {
        if (ex is OperationCanceledException)
        {
            return new InvalidOperationException(
                $"连接 {p.TargetNetId}（端口 {p.Port}）超时：目标未在 {p.TimeoutMs} ms 内响应。请核对 AMS NetId/端口、网线与防火墙，确认 TwinCAT 路由已启用且目标 PLC 在线。", ex);
        }

        if (ex is AdsErrorException ads)
        {
            return new InvalidOperationException(TranslateAds(ads.ErrorCode, "建立连接"), ex);
        }

        return new InvalidOperationException($"连接失败：{ex.Message}。请检查 AMS NetId、端口与网络连通性。", ex);
    }

    private static InvalidOperationException TranslateIo(Exception ex, string action)
    {
        if (ex is OperationCanceledException)
        {
            return new InvalidOperationException($"{action}超时：设备未在规定时间内响应，请检查网络负载与连接稳定性。", ex);
        }

        if (ex is AdsErrorException ads)
        {
            return new InvalidOperationException(TranslateAds(ads.ErrorCode, action), ex);
        }

        if (ex is ObjectDisposedException)
        {
            return new InvalidOperationException($"{action}失败：连接已关闭，请重新连接。", ex);
        }

        return new InvalidOperationException($"{action}失败：{ex.Message}", ex);
    }

    private static string TranslateAds(AdsErrorCode code, string action) => code switch
    {
        AdsErrorCode.TargetMachineNotFound => $"{action}失败：找不到目标 AMS NetId。请核对 NetId（如 192.168.1.10.1.1）、网卡路由与 TwinCAT 路由表，确认目标在线。",
        AdsErrorCode.TargetPortNotFound => $"{action}失败：目标 ADS 端口不存在。请核对端口号（PLC 运行时通常 851，NC 500，IO 300），确认对应运行时已启动。",
        AdsErrorCode.SyncTimeOut or AdsErrorCode.ClientSyncTimeOut or AdsErrorCode.DeviceTimeOut => $"{action}超时：设备未在规定时间内响应，请检查网络负载、连接稳定性与 PLC 任务负载。",
        AdsErrorCode.DeviceInvalidGroup => $"{action}失败：索引组（Group）无效。请核对索引组编号（如 PLC 标志存储 0x4020、DB 区 0x4040）。",
        AdsErrorCode.DeviceInvalidOffset => $"{action}失败：偏移地址（Offset）无效或越界，请核对偏移量与数据长度。",
        AdsErrorCode.DeviceInvalidSize => $"{action}失败：数据长度无效或越界，请核对 Size 与变量实际字节数。",
        AdsErrorCode.DeviceInvalidAccess => $"{action}失败：访问被拒绝或地址区不可访问，请核对变量权限与区域是否存在。",
        AdsErrorCode.DeviceSymbolNotFound => $"{action}失败：符号不存在或尚未下载到 PLC。请核对符号路径，确认程序已下载。",
        AdsErrorCode.DeviceSymbolNotActive => $"{action}失败：符号当前未激活（PLC 可能处于 Stop/Config 状态）。",
        AdsErrorCode.DeviceAccessDenied or AdsErrorCode.AccessDenied => $"{action}失败：访问被拒绝（权限不足）。",
        AdsErrorCode.DeviceBusy => $"{action}失败：设备忙，请稍后重试。",
        AdsErrorCode.InvalidAmsNetID => $"{action}失败：AMS NetId 无效。",
        AdsErrorCode.PortNotConnected => $"{action}失败：ADS 端口未连接，请重新连接。",
        AdsErrorCode.NoError => $"{action}成功。",
        _ => $"{action}失败：ADS 错误码 {code}（{(int)code}）。"
    };

    private static string MapAdsState(AdsState state) => state switch
    {
        AdsState.Run => "Run",
        AdsState.Stop => "Stop",
        AdsState.Init => "Init",
        AdsState.Idle => "Idle",
        AdsState.Reset => "Reset",
        AdsState.Start => "Start",
        AdsState.SaveConfig => "SaveConfig",
        AdsState.LoadConfig => "LoadConfig",
        AdsState.PowerFailure => "PowerFailure",
        AdsState.PowerGood => "PowerGood",
        AdsState.Error => "Error",
        AdsState.Shutdown => "Shutdown",
        AdsState.Suspend => "Suspend",
        AdsState.Resume => "Resume",
        AdsState.Config => "Config",
        AdsState.Reconfig => "Reconfig",
        AdsState.Stopping => "Stopping",
        AdsState.Incompatible => "Incompatible",
        AdsState.Exception => "Exception",
        _ => state.ToString()
    };

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        AdsClient? client = _client;
        _client = null;
        RemoteEndpoint = string.Empty;
        try
        {
            client?.Disconnect();
        }
        catch
        {
            // 断开异常忽略
        }

        client?.Dispose();
    }
}
