using System.Buffers;
using MQTTnet;
using MQTTnet.Exceptions;
using MQTTnet.Formatter;
using MQTTnet.Protocol;

using NetPortDebug.Services;
using NetPortDebug.Services.Protocols.Mqtt;

namespace NetPortDebug.Infrastructure.Protocols.Mqtt;

/// <summary>
/// MQTT 客户端适配器：仅在本目录引用 MQTTnet 第三方库，向上层 VM 暴露解耦后的参数、类型与中文异常信息。
/// 所有请求通过 <see cref="SemaphoreSlim"/> 串行化；回调事件均不在 UI 线程触发。
/// </summary>
public sealed class MqttClientAdapter : IMqttService
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IMqttClient? _client;
    private bool _disposed;

    /// <summary>当前是否已连接。</summary>
    public bool IsConnected => _client?.IsConnected == true;

    /// <summary>远端端点（用于日志与帧记录）。</summary>
    public string RemoteEndpoint { get; private set; } = string.Empty;

    /// <summary>收到 Broker 推送的应用消息（回调可能不在 UI 线程）。</summary>
    public event EventHandler<MqttReceivedMessage>? MessageReceived;

    /// <summary>连接被 Broker 意外断开（回调可能不在 UI 线程）。</summary>
    public event EventHandler? ConnectionLost;

    /// <summary>按参数连接 Broker。</summary>
    public async Task ConnectAsync(MqttConnectOptions options, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var factory = new MqttClientFactory();
        IMqttClient client = factory.CreateMqttClient();
        client.ApplicationMessageReceivedAsync += OnApplicationMessageReceived;
        client.DisconnectedAsync += OnDisconnected;

        var builder = new MqttClientOptionsBuilder()
            .WithTcpServer(options.Host, options.Port)
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(Math.Clamp(options.KeepAliveSeconds, 0, 65535)))
            .WithCleanStart(options.CleanStart)
            .WithTimeout(TimeSpan.FromMilliseconds(Math.Clamp(options.TimeoutMs, 500, 60000)))
            .WithProtocolVersion(options.Version == MqttProtocolOption.V500 ? MqttProtocolVersion.V500 : MqttProtocolVersion.V311);

        if (!string.IsNullOrWhiteSpace(options.ClientId))
        {
            builder.WithClientId(options.ClientId);
        }

        if (!string.IsNullOrWhiteSpace(options.Username))
        {
            builder.WithCredentials(options.Username, options.Password ?? string.Empty);
        }

        if (options.UseTls)
        {
            builder.WithTlsOptions(tls =>
            {
                tls.UseTls(true);
                if (options.IgnoreCertificateErrors)
                {
                    tls.WithAllowUntrustedCertificates(true);
                    tls.WithIgnoreCertificateChainErrors(true);
                    tls.WithCertificateValidationHandler(_ => true);
                }
            });
        }

        MqttClientOptions mqttOptions = builder.Build();
        MqttClientConnectResult result;
        try
        {
            result = await client.ConnectAsync(mqttOptions, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            SafeDispose(client);
            throw Translate(ex, "连接 Broker 失败");
        }

        if (result.ResultCode != MqttClientConnectResultCode.Success)
        {
            SafeDispose(client);
            throw new InvalidOperationException(
                $"连接被 Broker 拒绝：{MapConnectCode(result.ResultCode)}（{result.ReasonString}）。请检查 ClientId、用户名密码及 Broker 授权配置。");
        }

        _client = client;
        RemoteEndpoint = $"{options.Host}:{options.Port}";
    }

    /// <summary>主动断开连接并释放客户端。</summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        IMqttClient? client = _client;
        if (client is null)
        {
            return;
        }

        _client = null;
        try
        {
            var disconnectOptions = new MqttClientDisconnectOptionsBuilder().Build();
            await client.DisconnectAsync(disconnectOptions, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // 断开过程中的异常不阻断资源清理
            System.Diagnostics.Debug.WriteLine("MQTT disconnect: " + ex.Message);
        }
        finally
        {
            client.ApplicationMessageReceivedAsync -= OnApplicationMessageReceived;
            client.DisconnectedAsync -= OnDisconnected;
            SafeDispose(client);
        }
    }

    /// <summary>订阅一个主题过滤器。</summary>
    public async Task SubscribeAsync(string topic, MqttQosLevel qos, CancellationToken cancellationToken)
    {
        IMqttClient client = EnsureConnectedClient();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var options = new MqttClientSubscribeOptionsBuilder()
                .WithTopicFilter(topic, MapQos(qos))
                .Build();
            await client.SubscribeAsync(options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex, $"订阅主题 {topic} 失败");
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>取消订阅一个主题过滤器。</summary>
    public async Task UnsubscribeAsync(string topic, CancellationToken cancellationToken)
    {
        IMqttClient client = EnsureConnectedClient();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var options = new MqttClientUnsubscribeOptionsBuilder()
                .WithTopicFilter(topic)
                .Build();
            await client.UnsubscribeAsync(options, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw Translate(ex, $"取消订阅主题 {topic} 失败");
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>发布一条应用消息。</summary>
    public async Task PublishAsync(string topic, byte[] payload, MqttQosLevel qos, bool retain, CancellationToken cancellationToken)
    {
        IMqttClient client = EnsureConnectedClient();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var message = new MqttApplicationMessageBuilder()
                .WithTopic(topic)
                .WithPayload(payload)
                .WithQualityOfServiceLevel(MapQos(qos))
                .WithRetainFlag(retain)
                .Build();

            MqttClientPublishResult result = await client
                .PublishAsync(message, cancellationToken)
                .ConfigureAwait(false);

            if (!result.IsSuccess)
            {
                throw new InvalidOperationException($"发布被 Broker 拒绝：{result.ReasonCode} {result.ReasonString}");
            }
        }
        catch (Exception ex)
        {
            throw Translate(ex, $"发布主题 {topic} 失败");
        }
        finally
        {
            _gate.Release();
        }
    }

    private Task OnApplicationMessageReceived(MqttApplicationMessageReceivedEventArgs args)
    {
        var message = new MqttReceivedMessage
        {
            Topic = args.ApplicationMessage.Topic ?? string.Empty,
            Payload = args.ApplicationMessage.Payload.ToArray(),
            Qos = (int)args.ApplicationMessage.QualityOfServiceLevel,
            Retain = args.ApplicationMessage.Retain
        };
        MessageReceived?.Invoke(this, message);
        return Task.CompletedTask;
    }

    private Task OnDisconnected(MqttClientDisconnectedEventArgs args)
    {
        if (args.ClientWasConnected)
        {
            ConnectionLost?.Invoke(this, EventArgs.Empty);
        }

        return Task.CompletedTask;
    }

    private IMqttClient EnsureConnectedClient() =>
        _client ?? throw new InvalidOperationException("当前未连接到 Broker。");

    private static MqttQualityOfServiceLevel MapQos(MqttQosLevel qos) => qos switch
    {
        MqttQosLevel.AtLeastOnce => MqttQualityOfServiceLevel.AtLeastOnce,
        MqttQosLevel.ExactlyOnce => MqttQualityOfServiceLevel.ExactlyOnce,
        _ => MqttQualityOfServiceLevel.AtMostOnce
    };

    private static string MapConnectCode(MqttClientConnectResultCode code) => code switch
    {
        MqttClientConnectResultCode.Success => "已连接",
        MqttClientConnectResultCode.UnspecifiedError => "未指定错误",
        MqttClientConnectResultCode.MalformedPacket => "报文格式错误",
        MqttClientConnectResultCode.ProtocolError => "协议错误",
        MqttClientConnectResultCode.ImplementationSpecificError => "实现相关错误",
        MqttClientConnectResultCode.UnsupportedProtocolVersion => "不支持的协议版本",
        MqttClientConnectResultCode.ClientIdentifierNotValid => "ClientId 无效",
        MqttClientConnectResultCode.BadUserNameOrPassword => "用户名或密码错误",
        MqttClientConnectResultCode.NotAuthorized => "未授权",
        MqttClientConnectResultCode.ServerUnavailable => "Broker 不可用",
        MqttClientConnectResultCode.ServerBusy => "Broker 繁忙",
        MqttClientConnectResultCode.Banned => "已被 Broker 封禁",
        MqttClientConnectResultCode.BadAuthenticationMethod => "认证方式错误",
        MqttClientConnectResultCode.TopicNameInvalid => "主题名无效",
        MqttClientConnectResultCode.PacketTooLarge => "报文过大",
        MqttClientConnectResultCode.QuotaExceeded => "配额超限",
        MqttClientConnectResultCode.PayloadFormatInvalid => "载荷格式无效",
        MqttClientConnectResultCode.RetainNotSupported => "不支持 Retain",
        MqttClientConnectResultCode.QoSNotSupported => "不支持该 QoS",
        MqttClientConnectResultCode.UseAnotherServer => "需使用其他 Broker",
        MqttClientConnectResultCode.ServerMoved => "Broker 已迁移",
        MqttClientConnectResultCode.ConnectionRateExceeded => "连接频率超限",
        _ => code.ToString()
    };

    private static Exception Translate(Exception ex, string action)
    {
        Exception inner = ex;
        while (inner.InnerException is not null)
        {
            inner = inner.InnerException;
        }

        string detail = string.IsNullOrWhiteSpace(inner.Message) ? inner.GetType().Name : inner.Message;
        return inner switch
        {
            MqttCommunicationTimedOutException =>
                new TimeoutException($"{action}：连接 Broker 超时。请检查主机地址、端口号、防火墙及网络连通性后重试。"),
            MqttClientUnexpectedDisconnectReceivedException =>
                new InvalidOperationException($"{action}：连接被 Broker 意外断开（{detail}）。"),
            MqttClientNotConnectedException =>
                new InvalidOperationException($"{action}：当前未连接到 Broker。"),
            MqttProxyException =>
                new InvalidOperationException($"{action}：代理异常（{detail}）。"),
            MqttCommunicationException =>
                new InvalidOperationException($"{action}：通信异常（{detail}）。请检查 Broker 是否在线、地址端口是否正确。"),
            _ =>
                new InvalidOperationException($"{action}：{detail}")
        };
    }

    private static void SafeDispose(IMqttClient client)
    {
        try
        {
            client.Dispose();
        }
        catch
        {
            // 释放异常忽略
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
            _ = DisconnectAsync(CancellationToken.None);
        }
        catch
        {
            // 退出清理异常忽略
        }

        _gate.Dispose();
    }
}
