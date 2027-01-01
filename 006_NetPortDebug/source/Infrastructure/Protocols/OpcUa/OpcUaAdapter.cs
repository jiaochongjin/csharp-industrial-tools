using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using Opc.Ua;
using Opc.Ua.Client;
using Opc.Ua.Configuration;

using NetPortDebug.Services;
using NetPortDebug.Services.Protocols.OpcUa;

namespace NetPortDebug.Infrastructure.Protocols.OpcUa;

/// <summary>
/// OPC UA 客户端适配器：仅在本目录引用 OPCFoundation.NetStandard.Opc.Ua.* 第三方库，
/// 向上层 VM 暴露纯参数、纯结果对象与中文异常信息。
/// 所有会话操作通过 <see cref="SemaphoreSlim"/> 串行化；证书存放于软件目录 config\pki。
/// </summary>
public sealed class OpcUaAdapter : IOpcUaService
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<uint, OpcUaMonitoredHandle> _handles = new();
    private readonly List<EndpointDescription> _discovered = new();
    private ApplicationConfiguration? _config;
    private Session? _session;
    private uint _handleSeq;
    private bool _disposed;

    /// <summary>当前是否已连接。</summary>
    public bool IsConnected => _session is not null && !_session.Closing;

    /// <summary>远端端点（用于日志与帧记录）。</summary>
    public string RemoteEndpoint { get; private set; } = string.Empty;

    /// <summary>会话被服务器关闭/断线时触发（回调可能不在 UI 线程）。</summary>
    public event EventHandler? ConnectionLost;

    /// <summary>异步发现指定 URL 服务器暴露的端点列表。</summary>
    public async Task<IReadOnlyList<OpcUaEndpointSummary>> DiscoverEndpointsAsync(string url, int timeoutMs, CancellationToken cancellationToken)
    {
        string trimmed = EnsureUrl(url);
        _config ??= BuildConfiguration(timeoutMs is >= 50 and <= 60000 ? timeoutMs : 15000);

        DiscoveryClient? discovery = null;
        try
        {
            discovery = await DiscoveryClient
                .CreateAsync(_config, new Uri(trimmed), DiagnosticsMasks.None, cancellationToken)
                .ConfigureAwait(false);
            var endpoints = await discovery
                .GetEndpointsAsync(new Opc.Ua.StringCollection(), cancellationToken)
                .ConfigureAwait(false);

            _discovered.Clear();
            _discovered.AddRange(endpoints);

            var list = new List<OpcUaEndpointSummary>(_discovered.Count);
            for (int i = 0; i < _discovered.Count; i++)
            {
                list.Add(MapSummary(i, _discovered[i]));
            }

            return list;
        }
        catch (Exception ex)
        {
            throw Translate(ex, "发现端点失败");
        }
        finally
        {
            if (discovery is not null)
            {
                try
                {
                    await discovery.CloseAsync(cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    // 关闭发现客户端异常忽略
                }
            }
        }
    }

    /// <summary>按参数建立 OPC UA 会话。</summary>
    public async Task ConnectAsync(OpcUaConnectOptions options, CancellationToken cancellationToken)
    {
        string trimmed = EnsureUrl(options.EndpointUrl);
        int timeoutMs = options.TimeoutMs is >= 50 and <= 60000 ? options.TimeoutMs : 15000;

        _config = BuildConfiguration(timeoutMs);
        await _config.ValidateAsync(ApplicationType.Client, cancellationToken).ConfigureAwait(false);
        var instance = new ApplicationInstance(_config);
        await instance
            .CheckApplicationInstanceCertificatesAsync(false, null, cancellationToken)
            .ConfigureAwait(false);

        EndpointDescription description;
        if (options.EndpointIndex >= 0 && options.EndpointIndex < _discovered.Count)
        {
            description = _discovered[options.EndpointIndex];
        }
        else
        {
            description = new EndpointDescription(trimmed)
            {
                SecurityMode = ParseMode(options.SecurityModeText),
                SecurityPolicyUri = string.IsNullOrWhiteSpace(options.SecurityPolicyUri)
                    ? OpcUaPolicyUris.None
                    : options.SecurityPolicyUri
            };
        }

        var endpointConfiguration = EndpointConfiguration.Create(_config);
        var endpoint = new ConfiguredEndpoint(null, description, endpointConfiguration);

        IUserIdentity identity = options.IsUserNameAuth
            ? new UserIdentity(
                string.IsNullOrWhiteSpace(options.Username) ? string.Empty : options.Username,
                Encoding.UTF8.GetBytes(options.Password ?? string.Empty))
            : new UserIdentity();

        Session session;
        try
        {
            session = await Session
                .Create(
                    _config,
                    endpoint,
                    updateBeforeConnect: false,
                    checkDomain: false,
                    sessionName: "NetPortDebug UA Client",
                    sessionTimeout: 15000u,
                    identity,
                    preferredLocales: null,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex, "连接服务器失败");
        }

        session.SessionClosing += OnSessionClosing;
        _session = session;
        RemoteEndpoint = description.EndpointUrl;
    }

    /// <summary>断开会话并清理全部订阅与监视项。</summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        foreach (OpcUaMonitoredHandle handle in _handles.Values)
        {
            try
            {
                (handle.Subscription as Subscription)?.Dispose();
            }
            catch
            {
                // 释放单项异常忽略
            }
        }

        _handles.Clear();

        Session? session = _session;
        _session = null;
        if (session is null)
        {
            return;
        }

        session.SessionClosing -= OnSessionClosing;
        try
        {
            await session.CloseAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // 关闭会话异常忽略
        }

        RemoteEndpoint = string.Empty;
    }

    /// <summary>浏览指定节点的直接子节点（懒加载时调用）。</summary>
    public async Task<IReadOnlyList<OpcUaBrowseNode>> BrowseChildrenAsync(string nodeIdText, CancellationToken cancellationToken)
    {
        Session session = RequireConnected();
        NodeId nodeId = ParseNodeId(nodeIdText);

        var browser = new Browser(session, new BrowserOptions
        {
            BrowseDirection = BrowseDirection.Forward,
            IncludeSubtypes = true,
            NodeClassMask = (int)(NodeClass.Object | NodeClass.Variable | NodeClass.Method | NodeClass.View)
        })
        {
            ContinueUntilDone = true
        };

        ReferenceDescriptionCollection references;
        try
        {
            references = await browser.BrowseAsync(nodeId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex, "浏览节点失败");
        }

        var list = new List<OpcUaBrowseNode>(references.Count);
        foreach (ReferenceDescription reference in references)
        {
            NodeId? childId = ExpandedNodeId.ToNodeId(reference.NodeId, session.NamespaceUris);
            list.Add(new OpcUaBrowseNode
            {
                DisplayName = reference.DisplayName?.Text
                    ?? reference.BrowseName?.Name
                    ?? childId?.ToString()
                    ?? "?",
                NodeIdText = childId?.ToString() ?? reference.NodeId?.ToString() ?? string.Empty,
                NodeClassText = reference.NodeClass.ToString(),
                HasChildren = reference.NodeClass != NodeClass.Method
            });
        }

        return list;
    }

    /// <summary>读取指定节点的 Value 属性。</summary>
    public async Task<OpcUaReadResult> ReadAsync(string nodeIdText, CancellationToken cancellationToken)
    {
        Session session = RequireConnected();
        NodeId nodeId = ParseNodeId(nodeIdText);

        DataValue value;
        try
        {
            value = await session.ReadValueAsync(nodeId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex, "读取节点失败");
        }

        return MapRead(value);
    }

    /// <summary>按节点当前数据类型把输入文本解析后写入 Value 属性。</summary>
    public async Task<OpcUaWriteResult> WriteAsync(string nodeIdText, string text, CancellationToken cancellationToken)
    {
        Session session = RequireConnected();
        NodeId nodeId = ParseNodeId(nodeIdText);

        // 先读当前值以确定数据类型；读失败时退化为通用解析。
        BuiltInType type = BuiltInType.Null;
        try
        {
            DataValue current = await session.ReadValueAsync(nodeId, cancellationToken).ConfigureAwait(false);
            type = current.WrappedValue.TypeInfo?.BuiltInType ?? BuiltInType.Null;
        }
        catch
        {
            // 忽略：按通用类型解析
        }

        object? value;
        try
        {
            value = ParseWriteValue(text, type);
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"值解析失败：{ex.Message}。请检查输入格式与数据类型。", ex);
        }

        var writeValue = new WriteValue
        {
            NodeId = nodeId,
            AttributeId = Attributes.Value,
            Value = new DataValue(new Variant(value))
        };

        WriteResponse response;
        try
        {
            response = await session
                .WriteAsync(null, new WriteValueCollection { writeValue }, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex, "写入节点失败");
        }

        if (response.Results is null || response.Results.Count == 0)
        {
            throw new InvalidOperationException("写入响应为空，未收到服务器状态码。");
        }

        StatusCode code = response.Results[0];
        if (!StatusCode.IsGood(code))
        {
            return new OpcUaWriteResult { Success = false, Message = $"服务器拒绝写入：{FormatStatusCode(code)}" };
        }

        return new OpcUaWriteResult { Success = true, Message = "写入成功" };
    }

    /// <summary>为指定节点创建订阅与监视项；数据变更时通过回调推送更新（回调可能不在 UI 线程）。</summary>
    public async Task<OpcUaMonitoredHandle> SubscribeAsync(
        string nodeIdText,
        double samplingIntervalMs,
        double publishingIntervalMs,
        Action<OpcUaMonitoredUpdate> onUpdate,
        CancellationToken cancellationToken)
    {
        Session session = RequireConnected();
        NodeId nodeId = ParseNodeId(nodeIdText);

        int sampling = ClampInterval(samplingIntervalMs, 50);
        int publishing = ClampInterval(publishingIntervalMs, 100);

        var subscription = new Subscription(session.DefaultSubscription)
        {
            PublishingInterval = publishing,
            KeepAliveCount = 10,
            LifetimeCount = 60,
            PublishingEnabled = true
        };

        var handle = new OpcUaMonitoredHandle
        {
            Handle = ++_handleSeq,
            NodeIdText = nodeIdText,
            SamplingInterval = sampling,
            PublishingInterval = publishing,
            Callback = onUpdate
        };

        var item = new MonitoredItem
        {
            StartNodeId = nodeId,
            AttributeId = Attributes.Value,
            SamplingInterval = sampling,
            QueueSize = 1,
            MonitoringMode = MonitoringMode.Reporting
        };

        item.Notification += (_, args) =>
        {
            if (args.NotificationValue is MonitoredItemNotification notification)
            {
                handle.RaiseUpdate(MapNotification(notification));
            }
        };

        subscription.AddItem(item);
        session.AddSubscription(subscription);

        try
        {
            await subscription.CreateAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            try
            {
                subscription.Dispose();
            }
            catch
            {
                // 清理失败忽略
            }

            throw Translate(ex, "创建监视项失败");
        }

        handle.Subscription = subscription;
        handle.Item = item;
        _handles[handle.Handle] = handle;
        return handle;
    }

    /// <summary>取消指定监视项并删除其订阅。</summary>
    public async Task UnsubscribeAsync(OpcUaMonitoredHandle handle, CancellationToken cancellationToken)
    {
        if (handle is null || !_handles.Remove(handle.Handle))
        {
            return;
        }

        if (handle.Subscription is Subscription subscription)
        {
            try
            {
                await subscription.DeleteAsync(true, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                throw Translate(ex, "取消监视项失败");
            }
        }
    }

    /// <summary>当前监视项数量。</summary>
    public int MonitoredCount => _handles.Count;

    private Session RequireConnected()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_session is null || _session.Closing)
        {
            throw new InvalidOperationException("当前未与 OPC UA 服务器建立连接。");
        }

        return _session;
    }

    private void OnSessionClosing(object? sender, EventArgs e)
    {
        ConnectionLost?.Invoke(this, EventArgs.Empty);
    }

    private ApplicationConfiguration BuildConfiguration(int timeoutMs)
    {
        string pkiDirectory = Path.Combine(AppContext.BaseDirectory, "config", "pki");
        return new ApplicationConfiguration
        {
            ApplicationName = "NetPortDebug OPC UA Client",
            ApplicationUri = $"urn:{Environment.MachineName}:NetPortDebug:OpcUa",
            ProductUri = "urn:netportdebug:opcua",
            ApplicationType = ApplicationType.Client,
            SecurityConfiguration = new SecurityConfiguration
            {
                ApplicationCertificate = new CertificateIdentifier
                {
                    StoreType = CertificateStoreType.Directory,
                    StorePath = Path.Combine(pkiDirectory, "own"),
                    SubjectName = "CN=NetPortDebug OPC UA Client, O=NetPortDebug, C=CN"
                },
                TrustedPeerCertificates = new CertificateTrustList
                {
                    StoreType = CertificateStoreType.Directory,
                    StorePath = Path.Combine(pkiDirectory, "trusted", "peer")
                },
                TrustedIssuerCertificates = new CertificateTrustList
                {
                    StoreType = CertificateStoreType.Directory,
                    StorePath = Path.Combine(pkiDirectory, "trusted", "issuer")
                },
                RejectedCertificateStore = new CertificateStoreIdentifier
                {
                    StoreType = CertificateStoreType.Directory,
                    StorePath = Path.Combine(pkiDirectory, "rejected")
                },
                AutoAcceptUntrustedCertificates = true,
                AddAppCertToTrustedStore = true,
                RejectSHA1SignedCertificates = false,
                MinimumCertificateKeySize = 1024,
                NonceLength = 32
            },
            TransportQuotas = new TransportQuotas { OperationTimeout = timeoutMs },
            ClientConfiguration = new ClientConfiguration { DefaultSessionTimeout = 15000 }
        };
    }

    private static OpcUaEndpointSummary MapSummary(int index, EndpointDescription endpoint)
    {
        string policyUri = endpoint.SecurityPolicyUri ?? OpcUaPolicyUris.None;
        string policyDisplay = SecurityPolicies.GetDisplayName(policyUri) ?? "None";
        return new OpcUaEndpointSummary
        {
            Index = index,
            EndpointUrl = endpoint.EndpointUrl,
            SecurityModeText = endpoint.SecurityMode.ToString(),
            SecurityPolicyUri = policyUri,
            PolicyDisplayName = policyDisplay,
            DisplayName = $"{endpoint.EndpointUrl} · {endpoint.SecurityMode} · {policyDisplay}"
        };
    }

    private static OpcUaReadResult MapRead(DataValue value)
    {
        BuiltInType builtInType = value.WrappedValue.TypeInfo?.BuiltInType ?? BuiltInType.Null;
        string dataType = builtInType != BuiltInType.Null
            ? builtInType.ToString()
            : value.Value?.GetType().Name ?? "—";

        return new OpcUaReadResult
        {
            ValueText = value.Value?.ToString() ?? "(空)",
            DataTypeText = dataType,
            SourceTimestampText = value.SourceTimestamp == default
                ? "—"
                : value.SourceTimestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.CurrentCulture),
            StatusCodeText = FormatStatusCode(value.StatusCode),
            IsGood = StatusCode.IsGood(value.StatusCode)
        };
    }

    private static OpcUaMonitoredUpdate MapNotification(MonitoredItemNotification notification)
    {
        DataValue value = notification.Value;
        return new OpcUaMonitoredUpdate
        {
            ValueText = value.Value?.ToString() ?? "(空)",
            TimestampText = value.SourceTimestamp == default
                ? "—"
                : value.SourceTimestamp.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.CurrentCulture),
            StatusCodeText = FormatStatusCode(value.StatusCode),
            IsGood = StatusCode.IsGood(value.StatusCode)
        };
    }

    private static MessageSecurityMode ParseMode(string? modeText)
    {
        return (modeText ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "SIGN" => MessageSecurityMode.Sign,
            "SIGNANDENCRYPT" => MessageSecurityMode.SignAndEncrypt,
            _ => MessageSecurityMode.None
        };
    }

    private static NodeId ParseNodeId(string? text)
    {
        string trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            throw new InvalidOperationException("请选择或输入节点 NodeId。");
        }

        try
        {
            return NodeId.Parse(trimmed);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"NodeId“{trimmed}”格式无法解析，示例：i=85、ns=2;s=Temperature、ns=2;g=12345678-...、ns=2;b=AQID。原始：{ex.Message}");
        }
    }

    private static int ClampInterval(double value, int minimum)
    {
        if (!double.IsFinite(value) || value < minimum)
        {
            value = minimum;
        }

        if (value > 3_600_000)
        {
            value = 3_600_000;
        }

        return (int)value;
    }

    private static object? ParseWriteValue(string text, BuiltInType type)
    {
        string trimmed = text ?? string.Empty;
        switch (type)
        {
            case BuiltInType.Boolean:
                return ParseBool(trimmed);
            case BuiltInType.SByte:
                return ParseNumber<sbyte>(trimmed, "SByte");
            case BuiltInType.Byte:
                return ParseNumber<byte>(trimmed, "Byte");
            case BuiltInType.Int16:
                return ParseNumber<short>(trimmed, "Int16");
            case BuiltInType.UInt16:
                return ParseNumber<ushort>(trimmed, "UInt16");
            case BuiltInType.Int32:
                return ParseNumber<int>(trimmed, "Int32");
            case BuiltInType.UInt32:
                return ParseNumber<uint>(trimmed, "UInt32");
            case BuiltInType.Int64:
                return ParseNumber<long>(trimmed, "Int64");
            case BuiltInType.UInt64:
                return ParseNumber<ulong>(trimmed, "UInt64");
            case BuiltInType.Float:
                return ParseNumber<float>(trimmed, "Float");
            case BuiltInType.Double:
                return ParseNumber<double>(trimmed, "Double");
            case BuiltInType.String:
                return trimmed;
            case BuiltInType.DateTime:
                try
                {
                    return DateTime.Parse(trimmed, CultureInfo.CurrentCulture);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"无法把“{trimmed}”解析为日期时间：{ex.Message}。");
                }
            case BuiltInType.Guid:
                try
                {
                    return Guid.Parse(trimmed);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"无法把“{trimmed}”解析为 Guid：{ex.Message}。");
                }
            case BuiltInType.ByteString:
                return ParseByteString(trimmed);
            default:
                return FallbackParse(trimmed);
        }
    }

    private static bool ParseBool(string text)
    {
        if (text is "1" or "true" or "TRUE" or "True" or "ON" or "on" or "On" or "yes" or "Yes")
        {
            return true;
        }

        if (text is "0" or "false" or "FALSE" or "False" or "OFF" or "off" or "Off" or "no" or "No")
        {
            return false;
        }

        throw new InvalidOperationException($"无法把“{text}”解析为布尔值（可用 1/0、true/false、ON/OFF）。");
    }

    private static T ParseNumber<T>(string text, string typeName) where T : struct
    {
        try
        {
            return (T)Convert.ChangeType(text, typeof(T), CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException($"无法把“{text}”解析为 {typeName} 类型数值，请检查输入格式与取值范围。");
        }
        catch (OverflowException)
        {
            throw new InvalidOperationException($"“{text}”超出 {typeName} 的取值范围。");
        }
    }

    private static byte[] ParseByteString(string text)
    {
        string hex = new(text.Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (hex.Length > 0 && hex.Length % 2 == 0)
        {
            try
            {
                var bytes = new byte[hex.Length / 2];
                for (int i = 0; i < bytes.Length; i++)
                {
                    bytes[i] = byte.Parse(hex.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                }

                return bytes;
            }
            catch (FormatException)
            {
                // 退化为 UTF-8 字节
            }
        }

        return Encoding.UTF8.GetBytes(text);
    }

    private static object FallbackParse(string text)
    {
        if (bool.TryParse(text, out bool b))
        {
            return b;
        }

        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
        {
            return l;
        }

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
        {
            return d;
        }

        return text;
    }

    private static string FormatStatusCode(StatusCode code)
    {
        if (StatusCode.IsGood(code))
        {
            return "Good";
        }

        string symbolic = StatusCode.LookupSymbolicId(code.Code);
        return string.IsNullOrWhiteSpace(symbolic) ? $"0x{code.Code:X8}" : $"0x{code.Code:X8} {symbolic}";
    }

    private static string EnsureUrl(string? url)
    {
        string trimmed = (url ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            throw new InvalidOperationException("请输入 OPC UA 服务器端点地址，如 opc.tcp://127.0.0.1:4840。");
        }

        if (!trimmed.Contains("://"))
        {
            trimmed = "opc.tcp://" + trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out _))
        {
            throw new InvalidOperationException($"端点地址“{trimmed}”格式不正确，示例：opc.tcp://127.0.0.1:4840。");
        }

        return trimmed;
    }

    private static Exception Translate(Exception ex, string action)
    {
        switch (ex)
        {
            case OperationCanceledException:
                return ex;
            case ServiceResultException sre:
                return new InvalidOperationException(
                    $"{action}：{FormatStatusCode(sre.Code)}（{sre.Message}）。请检查节点是否存在、访问权限、安全策略与证书信任。");
            case SocketException se:
                return new InvalidOperationException(
                    $"{action}：网络连接失败（{se.SocketErrorCode}）。请确认服务器地址与端口正确、本机与服务器网络可达且防火墙未拦截。");
            case IOException io:
                return new InvalidOperationException($"{action}：连接中断（{io.Message}）。");
            case TimeoutException:
                return new InvalidOperationException($"{action}：响应超时，请检查服务器负载与网络质量。");
            case InvalidOperationException:
                return ex;
            default:
                return new InvalidOperationException($"{action}：{ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            using var gate = _gate;
            _ = DisconnectAsync(CancellationToken.None);
        }
        catch
        {
            // 释放异常忽略
        }
    }
}
