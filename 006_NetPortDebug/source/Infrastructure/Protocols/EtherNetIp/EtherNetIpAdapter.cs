using System.Collections;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using libplctag;
using libplctag.DataTypes;

using NetPortDebug.Services;
using NetPortDebug.Services.Protocols.EtherNetIp;

namespace NetPortDebug.Infrastructure.Protocols.EtherNetIp;

/// <summary>
/// EtherNet/IP（CIP 标签，含 Allen-Bradley 与欧姆龙 NJ/NX）适配器（libplctag 1.6.0）。
/// 第三方协议库引用仅集中在本目录；向上层暴露解耦后的参数、类型与结果。
/// libplctag 以标签为中心：无持久 PLC 级会话，Tag 在首次读写时按需初始化，
/// 已创建的 Tag 按“类型 + 个数 + 标签名”缓存复用，断开时统一释放。
/// </summary>
public sealed class EtherNetIpAdapter : IEtherNetIpService
{
    private readonly Dictionary<string, CachedTag> _tags = new(StringComparer.Ordinal);
    private EnipConnectionOptions? _options;
    private bool _disposed;

    private sealed class CachedTag
    {
        public required ITag Tag { get; init; }

        public bool Initialized { get; set; }
    }

    /// <summary>当前是否处于已连接状态。</summary>
    public bool IsConnected => _options is not null;

    /// <summary>远端端点（日志 / 帧记录用）。</summary>
    public string RemoteEndpoint { get; private set; } = string.Empty;

    /// <summary>校验连接参数并进入已连接状态（libplctag 无需建立持久会话，可达性由首次读写探测）。</summary>
    public Task ConnectAsync(EnipConnectionOptions options, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.Gateway))
        {
            throw new InvalidOperationException("请输入 PLC 的网关 IP 地址。");
        }

        if (options.TimeoutMs is < 500 or > 60000)
        {
            throw new InvalidOperationException("超时时间必须在 500–60000 ms 之间。");
        }

        _options = options;
        RemoteEndpoint = $"{options.Gateway.Trim()}:{options.Port}";
        return Task.CompletedTask;
    }

    /// <summary>释放所有已创建的 Tag。</summary>
    public void Disconnect()
    {
        foreach (CachedTag cached in _tags.Values)
        {
            try
            {
                (cached.Tag as IDisposable)?.Dispose();
            }
            catch
            {
                // 释放异常忽略
            }
        }

        _tags.Clear();
        _options = null;
        RemoteEndpoint = string.Empty;
    }

    /// <summary>读取单个标签（元素个数大于 1 时按数组读取并以逗号拼接）。</summary>
    public async Task<EnipReadResult> ReadAsync(string tagName, EnipDataType type, int elementCount, CancellationToken ct)
    {
        EnsureConnected();
        int count = NormalizeCount(type, elementCount);
        CachedTag cached = GetOrCreate(tagName, type, count);

        object? value;
        try
        {
            value = await Task.Run(() =>
            {
                EnsureInitialized(cached);
                return cached.Tag.Read();
            }, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex, "读取");
        }

        return new EnipReadResult
        {
            ValueText = FormatValue(value, count > 1),
            ElementCount = count
        };
    }

    /// <summary>按类型把值写入标签。</summary>
    public async Task WriteAsync(string tagName, EnipDataType type, int elementCount, string valueText, CancellationToken ct)
    {
        EnsureConnected();
        int count = NormalizeCount(type, elementCount);
        CachedTag cached = GetOrCreate(tagName, type, count);
        object value = ParseValue(type, valueText, count);

        try
        {
            await Task.Run(() =>
            {
                EnsureInitialized(cached);
                cached.Tag.Value = value;
                cached.Tag.Write();
            }, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex, "写入");
        }
    }

    /// <summary>枚举 AB 控制器标签（TagInfo 列表）。NJ/NX 不支持枚举，由上层拦截提示。</summary>
    public async Task<IReadOnlyList<EnipTagInfo>> ListTagsAsync(CancellationToken ct)
    {
        EnsureConnected();
        EnipConnectionOptions o = _options!;

        var tag = new Tag<TagInfoPlcMapper, TagInfo[]>
        {
            Name = "@tags",
            Gateway = o.Gateway.Trim(),
            Path = o.Path,
            PlcType = MapPlcType(o.Kind),
            Protocol = Protocol.ab_eip,
            Timeout = TimeSpan.FromMilliseconds(o.TimeoutMs)
        };

        try
        {
            await Task.Run(() =>
            {
                tag.Initialize();
                tag.Read();
            }, ct).ConfigureAwait(false);

            TagInfo[]? infos = tag.Value;
            var list = new List<EnipTagInfo>();
            if (infos is not null)
            {
                foreach (TagInfo info in infos)
                {
                    list.Add(new EnipTagInfo
                    {
                        Name = info.Name ?? string.Empty,
                        TypeText = info.Type.ToString(CultureInfo.InvariantCulture),
                        SizeText = info.Length.ToString(CultureInfo.InvariantCulture)
                    });
                }
            }

            return list;
        }
        catch (Exception ex)
        {
            throw Translate(ex, "枚举标签");
        }
    }

    private CachedTag GetOrCreate(string name, EnipDataType type, int count)
    {
        string key = $"{type}|{count}|{name}";
        if (_tags.TryGetValue(key, out CachedTag? existing))
        {
            return existing;
        }

        ITag tag = CreateTag(name, type, count);
        var cached = new CachedTag { Tag = tag };
        _tags[key] = cached;
        return cached;
    }

    private ITag CreateTag(string name, EnipDataType type, int count)
    {
        EnipConnectionOptions o = _options!;
        return type switch
        {
            EnipDataType.Bool => count == 1
                ? Build<BoolPlcMapper, bool>(name, o, count)
                : Build<BoolPlcMapper, bool[]>(name, o, count),
            EnipDataType.Sint => count == 1
                ? Build<SintPlcMapper, sbyte>(name, o, count)
                : Build<SintPlcMapper, sbyte[]>(name, o, count),
            EnipDataType.Int => count == 1
                ? Build<IntPlcMapper, short>(name, o, count)
                : Build<IntPlcMapper, short[]>(name, o, count),
            EnipDataType.Dint => count == 1
                ? Build<DintPlcMapper, int>(name, o, count)
                : Build<DintPlcMapper, int[]>(name, o, count),
            EnipDataType.Lint => count == 1
                ? Build<LintPlcMapper, long>(name, o, count)
                : Build<LintPlcMapper, long[]>(name, o, count),
            EnipDataType.Real => count == 1
                ? Build<RealPlcMapper, float>(name, o, count)
                : Build<RealPlcMapper, float[]>(name, o, count),
            EnipDataType.Lreal => count == 1
                ? Build<LrealPlcMapper, double>(name, o, count)
                : Build<LrealPlcMapper, double[]>(name, o, count),
            _ => Build<StringPlcMapper, string>(name, o, count)
        };
    }

    private static Tag<Mapper, T> Build<Mapper, T>(string name, EnipConnectionOptions o, int count)
        where Mapper : IPlcMapper<T>, new()
    {
        return new Tag<Mapper, T>
        {
            Name = name,
            Gateway = o.Gateway.Trim(),
            Path = o.Path,
            PlcType = MapPlcType(o.Kind),
            Protocol = Protocol.ab_eip,
            Timeout = TimeSpan.FromMilliseconds(o.TimeoutMs),
            ArrayDimensions = count == 1 ? null : new[] { count }
        };
    }

    private static PlcType MapPlcType(EnipPlcKind kind) => kind == EnipPlcKind.OmronNx ? PlcType.Omron : PlcType.ControlLogix;

    private static int NormalizeCount(EnipDataType type, int elementCount)
    {
        // 内置 String mapper 仅支持单值字符串，数组个数强制为 1。
        if (type == EnipDataType.String)
        {
            return 1;
        }

        return elementCount < 1 ? 1 : elementCount;
    }

    private static void EnsureInitialized(CachedTag cached)
    {
        if (!cached.Initialized)
        {
            cached.Tag.Initialize();
            cached.Initialized = true;
        }
    }

    private static object ParseValue(EnipDataType type, string text, int count)
    {
        string v = (text ?? string.Empty).Trim();
        if (count == 1)
        {
            return ParseScalar(type, v);
        }

        string[] tokens = v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return type switch
        {
            EnipDataType.Bool => tokens.Select(ParseBool).ToArray(),
            EnipDataType.Sint => tokens.Select(ParseSbyte).ToArray(),
            EnipDataType.Int => tokens.Select(ParseShort).ToArray(),
            EnipDataType.Dint => tokens.Select(ParseInt).ToArray(),
            EnipDataType.Lint => tokens.Select(ParseLong).ToArray(),
            EnipDataType.Real => tokens.Select(ParseFloat).ToArray(),
            EnipDataType.Lreal => tokens.Select(ParseDouble).ToArray(),
            _ => v
        };
    }

    private static object ParseScalar(EnipDataType type, string v) => type switch
    {
        EnipDataType.Bool => ParseBool(v),
        EnipDataType.Sint => ParseSbyte(v),
        EnipDataType.Int => ParseShort(v),
        EnipDataType.Dint => ParseInt(v),
        EnipDataType.Lint => ParseLong(v),
        EnipDataType.Real => ParseFloat(v),
        EnipDataType.Lreal => ParseDouble(v),
        _ => v
    };

    private static bool ParseBool(string v) =>
        bool.TryParse(v, out bool b) ? b : v is "1" or "on" or "On" or "ON" or "yes" or "Yes" or "YES";

    private static sbyte ParseSbyte(string v) => sbyte.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out sbyte r)
        ? r : throw Format(v, "SInt（-128 ~ 127）");

    private static short ParseShort(string v) => short.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out short r)
        ? r : throw Format(v, "Int（-32768 ~ 32767）");

    private static int ParseInt(string v) => int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int r)
        ? r : throw Format(v, "DInt（-2147483648 ~ 2147483647）");

    private static long ParseLong(string v) => long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out long r)
        ? r : throw Format(v, "LInt（64 位整数）");

    private static float ParseFloat(string v) => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float r)
        ? r : throw Format(v, "Real（32 位浮点）");

    private static double ParseDouble(string v) => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double r)
        ? r : throw Format(v, "LReal（64 位浮点）");

    private static FormatException Format(string value, string expected) =>
        new($"值“{value}”无法解析为 {expected}。");

    private static string FormatValue(object? value, bool isArray)
    {
        if (value is null)
        {
            return string.Empty;
        }

        if (!isArray)
        {
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        var items = new List<string>();
        foreach (object? item in (IEnumerable)value)
        {
            items.Add(item?.ToString() ?? string.Empty);
        }

        return string.Join(", ", items);
    }

    private void EnsureConnected()
    {
        if (_options is null)
        {
            throw new InvalidOperationException("当前未连接 EtherNet/IP PLC。");
        }
    }

    private static Exception Translate(Exception ex, string action)
    {
        if (ex is OperationCanceledException)
        {
            return new InvalidOperationException($"{action}超时：PLC 未在规定时间内响应，请检查网络负载与连接稳定性。", ex);
        }

        if (ex is SocketException || ex is IOException)
        {
            return new InvalidOperationException($"{action}失败：网络连接中断（{ex.Message}），PLC 可能已掉线。", ex);
        }

        string msg = ex.Message ?? string.Empty;
        string lower = msg.ToLowerInvariant();

        if (msg.Contains("ERR_TIMEOUT") || lower.Contains("timeout"))
        {
            return new InvalidOperationException(
                $"{action}超时：PLC 未在规定时间内响应。请检查 IP、网线、端口 44818、路由与背板路径（Path）。", ex);
        }

        if (msg.Contains("ERR_NOT_FOUND") || lower.Contains("not found") || lower.Contains("no data"))
        {
            return new InvalidOperationException(
                $"{action}失败：标签不存在或未公开。AB 请核对 Controller Tags / 程序标签名称；NJ/NX 需在 Sysmac Studio 将变量 Network Publish（网络公开）设为 输入/输出。", ex);
        }

        if (msg.Contains("ERR_BAD_GATEWAY") || msg.Contains("ERR_OPEN") || msg.Contains("ERR_WINSOCK")
            || msg.Contains("ERR_BAD_CONNECTION") || lower.Contains("winsock") || lower.Contains("connection"))
        {
            return new InvalidOperationException(
                $"{action}失败：无法连接 PLC（主机不可达或连接被拒）。请核对 IP 地址、网线、防火墙与 EtherNet/IP 端口 44818。", ex);
        }

        if (msg.Contains("ERR_BAD_DEVICE") || msg.Contains("ERR_BAD_PARAM") || lower.Contains("device"))
        {
            return new InvalidOperationException(
                $"{action}失败：PLC 设备不存在或路由路径错误。请核对背板路径（Path，AB 通常为 1,0）与网关地址。", ex);
        }

        if (msg.Contains("ERR_REMOTE_ERR") || msg.Contains("ERR_NOT_ALLOWED") || lower.Contains("remote"))
        {
            return new InvalidOperationException(
                $"{action}失败：PLC 拒绝访问。标签可能为只读、不存在或未公开，请核对标签名、类型与变量公开设置。", ex);
        }

        if (msg.Contains("ERR_BAD_DATA") || msg.Contains("ERR_ENCODE") || msg.Contains("ERR_BAD_REPLY") || msg.Contains("ERR_BAD_STATUS"))
        {
            return new InvalidOperationException(
                $"{action}失败：返回数据解析异常。请核对标签数据类型、数组个数与值的类型是否匹配。", ex);
        }

        return new InvalidOperationException($"{action}失败：{msg}", ex);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Disconnect();
    }
}
