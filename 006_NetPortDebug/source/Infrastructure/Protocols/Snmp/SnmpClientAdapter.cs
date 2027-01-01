using System.Net;
using System.Net.Sockets;
using Lextm.SharpSnmpLib;
using Lextm.SharpSnmpLib.Messaging;
using Lextm.SharpSnmpLib.Security;
using SnmpTimeoutException = Lextm.SharpSnmpLib.Messaging.TimeoutException;

using NetPortDebug.Services;
using NetPortDebug.Services.Protocols.Snmp;

namespace NetPortDebug.Infrastructure.Protocols.Snmp;

/// <summary>
/// SNMP 适配器：仅在本目录引用 SharpSnmpLib 第三方库，向上层暴露解耦后的参数与结果。
/// SNMP 基于无连接 UDP，适配器不维护长连接；每次 GET / WALK 按当前参数发起请求。
/// 库同步阻塞 API 用 <see cref="Task.Run"/> 包裹，带 linked 超时与取消令牌；所有请求经信号量串行化。
/// </summary>
public sealed class SnmpClientAdapter : ISnmpService
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    private SnmpConnectionOptions? _options;
    private IPEndPoint? _endpoint;
    private bool _disposed;

    /// <summary>远端端点（用于日志与帧记录）。</summary>
    public string RemoteEndpoint { get; private set; } = string.Empty;

    /// <summary>保存连接参数并解析目标地址，供后续 GET / WALK 使用。</summary>
    public void Configure(SnmpConnectionOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Host))
        {
            throw new InvalidOperationException("请输入目标设备的 IP 地址或主机名。");
        }

        if (options.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("端口号必须在 1–65535 之间的整数。");
        }

        if (string.IsNullOrWhiteSpace(options.Community))
        {
            throw new InvalidOperationException("请输入 Community（团体名）。");
        }

        IPAddress? ip = TryResolve(options.Host.Trim());
        if (ip is null)
        {
            throw new InvalidOperationException($"无法解析主机“{options.Host.Trim()}”的 IP 地址，请检查目标地址是否正确。");
        }

        _options = options;
        _endpoint = new IPEndPoint(ip, options.Port);
        RemoteEndpoint = $"{options.Host.Trim()}:{options.Port}";
    }

    /// <summary>对单个或多个 OID 执行 GET。</summary>
    public async Task<IReadOnlyList<SnmpValueItem>> GetAsync(IReadOnlyList<string> oids, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        if (oids.Count == 0)
        {
            return Array.Empty<SnmpValueItem>();
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => GetCore(oids), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>从指定根 OID 开始 WALK（子树遍历），逐条通过进度回调投递结果。</summary>
    public async Task<IReadOnlyList<SnmpValueItem>> WalkAsync(
        string rootOid,
        int maxCount,
        IProgress<SnmpValueItem>? progress,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();
        if (string.IsNullOrWhiteSpace(rootOid))
        {
            throw new InvalidOperationException("请输入 WALK 起始 OID。");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => WalkCore(rootOid.Trim(), maxCount, progress, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private IReadOnlyList<SnmpValueItem> GetCore(IReadOnlyList<string> oids)
    {
        SnmpConnectionOptions options = _options!;
        var variables = oids.Select(oid => new Variable(new ObjectIdentifier(NormalizeOid(oid)))).ToList();
        var variablesOut = new List<Variable>();

        Exception? lastError = null;
        for (int attempt = 0; attempt <= options.Retries; attempt++)
        {
            try
            {
                IList<Variable> response = Messenger.Get(
                    MapVersion(options.Version),
                    _endpoint!,
                    new OctetString(options.Community),
                    variables,
                    options.TimeoutMs);

                variablesOut.AddRange(response);
                return variablesOut.Select(Convert).ToList();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lastError = ex;
                if (attempt < options.Retries)
                {
                    continue;
                }
            }
        }

        throw Translate(lastError!, options.TimeoutMs);
    }

    private IReadOnlyList<SnmpValueItem> WalkCore(
        string rootOid,
        int maxCount,
        IProgress<SnmpValueItem>? progress,
        CancellationToken cancellationToken)
    {
        SnmpConnectionOptions options = _options!;
        var output = new List<Variable>();

        Exception? lastError = null;
        for (int attempt = 0; attempt <= options.Retries; attempt++)
        {
            try
            {
                Messenger.Walk(
                    MapVersion(options.Version),
                    _endpoint!,
                    new OctetString(options.Community),
                    new ObjectIdentifier(NormalizeOid(rootOid)),
                    output,
                    options.TimeoutMs,
                    WalkMode.WithinSubtree);

                var results = new List<SnmpValueItem>();
                foreach (Variable variable in output)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (results.Count >= maxCount)
                    {
                        break;
                    }

                    SnmpValueItem item = Convert(variable);
                    results.Add(item);
                    progress?.Report(item);
                }

                return results;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastError = ex;
                if (attempt < options.Retries)
                {
                    continue;
                }
            }
        }

        throw Translate(lastError!, options.TimeoutMs);
    }

    private static SnmpValueItem Convert(Variable variable)
    {
        ISnmpData? data = variable.Data;
        SnmpType type = data?.TypeCode ?? SnmpType.Unknown;
        bool isError = type is SnmpType.NoSuchObject or SnmpType.NoSuchInstance or SnmpType.EndOfMibView;

        return new SnmpValueItem
        {
            Oid = variable.Id.ToString(),
            TypeName = TypeName(type),
            ValueText = data?.ToString() ?? string.Empty,
            IsError = isError
        };
    }

    private static VersionCode MapVersion(SnmpProtocolVersion version) =>
        version == SnmpProtocolVersion.V1 ? VersionCode.V1 : VersionCode.V2U;

    private static string TypeName(SnmpType type) => type switch
    {
        SnmpType.Integer32 => "Integer32",
        SnmpType.OctetString => "字符串",
        SnmpType.Null => "Null",
        SnmpType.ObjectIdentifier => "OID",
        SnmpType.IPAddress => "IP 地址",
        SnmpType.Counter32 => "Counter32",
        SnmpType.Gauge32 => "Gauge32",
        SnmpType.TimeTicks => "TimeTicks",
        SnmpType.Opaque => "Opaque",
        SnmpType.NetAddress => "NetAddress",
        SnmpType.Counter64 => "Counter64",
        SnmpType.Unsigned32 => "Unsigned32",
        SnmpType.NoSuchObject => "NoSuchObject",
        SnmpType.NoSuchInstance => "NoSuchInstance",
        SnmpType.EndOfMibView => "EndOfMibView",
        _ => "Unknown"
    };

    private static string NormalizeOid(string? oid)
    {
        string value = (oid ?? string.Empty).Trim();
        return value.StartsWith('.') ? value[1..] : value;
    }

    private static IPAddress? TryResolve(string host)
    {
        if (IPAddress.TryParse(host, out IPAddress? parsed))
        {
            return parsed;
        }

        try
        {
            IPAddress[] addresses = Dns.GetHostAddresses(host);
            return addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses.FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    private void EnsureConfigured()
    {
        if (_options is null || _endpoint is null)
        {
            throw new InvalidOperationException("SNMP 参数尚未配置，请先填写并连接。");
        }
    }

    private static Exception Translate(Exception ex, int timeoutMs)
    {
        return ex switch
        {
            OperationCanceledException => ex,
            SnmpTimeoutException => new InvalidOperationException(
                $"SNMP 请求超时（{timeoutMs} ms 内无响应）。请检查目标 IP、UDP 161 端口、Community 团体名、设备访问控制列表与防火墙是否放行。"),
            SocketException socket => new InvalidOperationException(
                $"网络错误：{socket.Message}。请检查目标 IP 是否可达、UDP 161 端口是否被占用或拦截。"),
            ErrorException error => new InvalidOperationException($"SNMP 响应错误：{error.Message}。"),
            OperationException operation => new InvalidOperationException($"SNMP 操作失败：{operation.Message}。"),
            _ => new InvalidOperationException($"SNMP 请求失败：{ex.Message}")
        };
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _gate.Dispose();
    }
}
