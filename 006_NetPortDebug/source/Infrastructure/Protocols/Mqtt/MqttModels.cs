namespace NetPortDebug.Infrastructure.Protocols.Mqtt;

/// <summary>MQTT 协议版本（与第三方库解耦）。</summary>
public enum MqttProtocolOption
{
    V311,
    V500
}

/// <summary>发布 / 订阅 QoS 等级（与第三方库解耦）。</summary>
public enum MqttQosLevel
{
    AtMostOnce,
    AtLeastOnce,
    ExactlyOnce
}

/// <summary>连接参数（与第三方 MQTTnet 库解耦，VM 只依赖本记录）。</summary>
public sealed record MqttConnectOptions(
    string Host,
    int Port,
    bool UseTls,
    bool IgnoreCertificateErrors,
    string ClientId,
    string Username,
    string Password,
    int KeepAliveSeconds,
    bool CleanStart,
    MqttProtocolOption Version,
    int TimeoutMs);

/// <summary>Broker 推送过来的一条应用消息（解耦后的纯数据）。</summary>
public sealed class MqttReceivedMessage
{
    public string Topic { get; init; } = string.Empty;

    public byte[] Payload { get; init; } = Array.Empty<byte>();

    public int Qos { get; init; }

    public bool Retain { get; init; }
}
