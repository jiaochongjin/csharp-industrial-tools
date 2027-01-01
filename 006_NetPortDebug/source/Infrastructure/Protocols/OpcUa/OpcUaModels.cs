namespace NetPortDebug.Infrastructure.Protocols.OpcUa;

/// <summary>安全策略 None 的 UA 策略 URI（与 Opc.Ua.SecurityPolicies.None 对应，避免上层引用第三方常量）。</summary>
public static class OpcUaPolicyUris
{
    public const string None = "http://opcfoundation.org/UA/SecurityPolicy#None";
    public const string Basic128Rsa15 = "http://opcfoundation.org/UA/SecurityPolicy#Basic128Rsa15";
    public const string Basic256 = "http://opcfoundation.org/UA/SecurityPolicy#Basic256";
    public const string Basic256Sha256 = "http://opcfoundation.org/UA/SecurityPolicy#Basic256Sha256";
    public const string Aes128Sha256RsaOaep = "http://opcfoundation.org/UA/SecurityPolicy#Aes128_Sha256_RsaOaep";
    public const string Aes256Sha256RsaPss = "http://opcfoundation.org/UA/SecurityPolicy#Aes256_Sha256_RsaPss";
}

/// <summary>发现到的服务器端点摘要（不含第三方库类型，供界面下拉与回填使用）。</summary>
public sealed class OpcUaEndpointSummary
{
    /// <summary>在适配器缓存端点列表中的下标，连接时回传。</summary>
    public int Index { get; init; }

    public string EndpointUrl { get; init; } = string.Empty;

    public string SecurityModeText { get; init; } = string.Empty;

    public string SecurityPolicyUri { get; init; } = string.Empty;

    public string PolicyDisplayName { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;
}

/// <summary>地址空间浏览节点（纯展示模型）。</summary>
public sealed class OpcUaBrowseNode
{
    public string DisplayName { get; init; } = string.Empty;

    public string NodeIdText { get; init; } = string.Empty;

    public string NodeClassText { get; init; } = string.Empty;

    /// <summary>是否可能包含子节点（用于懒加载占位）。</summary>
    public bool HasChildren { get; init; }
}

/// <summary>单次读取结果。</summary>
public sealed class OpcUaReadResult
{
    public string ValueText { get; init; } = string.Empty;

    public string DataTypeText { get; init; } = string.Empty;

    public string SourceTimestampText { get; init; } = string.Empty;

    public string StatusCodeText { get; init; } = string.Empty;

    public bool IsGood { get; init; }
}

/// <summary>写入结果。</summary>
public sealed class OpcUaWriteResult
{
    public bool Success { get; init; }

    public string Message { get; init; } = string.Empty;
}

/// <summary>监视项一次数据变更通知。</summary>
public sealed class OpcUaMonitoredUpdate
{
    public string ValueText { get; init; } = string.Empty;

    public string TimestampText { get; init; } = string.Empty;

    public string StatusCodeText { get; init; } = string.Empty;

    public bool IsGood { get; init; }
}

/// <summary>连接参数（与第三方库解耦，VM 只构造本对象）。</summary>
public sealed class OpcUaConnectOptions
{
    public string EndpointUrl { get; init; } = string.Empty;

    public string SecurityPolicyUri { get; init; } = OpcUaPolicyUris.None;

    /// <summary>None / Sign / SignAndEncrypt。</summary>
    public string SecurityModeText { get; init; } = "None";

    public bool IsUserNameAuth { get; init; }

    public string Username { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    public int TimeoutMs { get; init; } = 15000;

    /// <summary>选中的发现端点下标；-1 表示按手动填写的地址/策略/模式连接。</summary>
    public int EndpointIndex { get; init; } = -1;
}

/// <summary>
/// 监视项句柄：由适配器创建，内部持有订阅与监视项；上层只持有引用用于取消订阅。
/// </summary>
public sealed class OpcUaMonitoredHandle
{
    internal uint Handle { get; set; }

    public string NodeIdText { get; init; } = string.Empty;

    public double SamplingInterval { get; init; }

    public double PublishingInterval { get; init; }

    internal object? Subscription { get; set; }

    internal object? Item { get; set; }

    internal Action<OpcUaMonitoredUpdate>? Callback { get; set; }

    internal void RaiseUpdate(OpcUaMonitoredUpdate update) => Callback?.Invoke(update);
}
