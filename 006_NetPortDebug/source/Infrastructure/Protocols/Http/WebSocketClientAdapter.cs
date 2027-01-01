using System.IO;
using System.Net.WebSockets;

using NetPortDebug.Services;
using NetPortDebug.Services.Protocols.Http;

namespace NetPortDebug.Infrastructure.Protocols.Http;

/// <summary>
/// WebSocket 客户端适配器：封装 <see cref="ClientWebSocket"/>，负责连接、收发与后台接收循环。
/// 仅使用 .NET 内置类型。
/// </summary>
public sealed class WebSocketClientAdapter : IWebSocketService
{
    private ClientWebSocket? _ws;

    /// <summary>当前是否已建立 WebSocket 连接。</summary>
    public bool IsConnected => _ws?.State == WebSocketState.Open;

    /// <summary>连接目标地址（用于日志与帧记录）。</summary>
    public string Remote { get; private set; } = string.Empty;

    /// <summary>建立 WebSocket 连接并携带可选请求头。</summary>
    public async Task ConnectAsync(string url, IReadOnlyList<KeyValuePair<string, string>> headers, CancellationToken cancellationToken)
    {
        var ws = new ClientWebSocket();
        foreach (KeyValuePair<string, string> header in headers)
        {
            ws.Options.SetRequestHeader(header.Key, header.Value);
        }

        await ws.ConnectAsync(new Uri(url), cancellationToken).ConfigureAwait(false);
        _ws = ws;
        Remote = url;
    }

    /// <summary>发送一条消息（文本或二进制）。</summary>
    public async Task SendAsync(byte[] payload, bool isText, CancellationToken cancellationToken)
    {
        ClientWebSocket ws = _ws ?? throw new InvalidOperationException("WebSocket 尚未连接。");
        if (ws.State != WebSocketState.Open)
        {
            throw new InvalidOperationException("WebSocket 连接已关闭，无法发送。");
        }

        await ws.SendAsync(
            payload,
            isText ? WebSocketMessageType.Text : WebSocketMessageType.Binary,
            true,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>后台接收循环：聚合完整消息后回调 <paramref name="onMessage"/>；对端关闭时返回。</summary>
    public async Task ReceiveLoopAsync(Func<byte[], bool, Task> onMessage, CancellationToken cancellationToken)
    {
        ClientWebSocket ws = _ws ?? throw new InvalidOperationException("WebSocket 尚未连接。");
        var buffer = new byte[8192];

        while (!cancellationToken.IsCancellationRequested)
        {
            using var messageBuffer = new MemoryStream();
            ValueWebSocketReceiveResult result;
            do
            {
                result = await ws.ReceiveAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    return;
                }

                messageBuffer.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            await onMessage(messageBuffer.ToArray(), result.MessageType == WebSocketMessageType.Text)
                .ConfigureAwait(false);
        }
    }

    /// <summary>关闭 WebSocket 连接并释放实例。</summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken)
    {
        ClientWebSocket? ws = _ws;
        _ws = null;
        if (ws is null)
        {
            return;
        }

        try
        {
            if (ws.State == WebSocketState.Open)
            {
                await ws.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "客户端关闭",
                    cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            // 关闭异常忽略，直接释放
        }
        finally
        {
            ws.Dispose();
        }
    }

    public void Dispose()
    {
        try
        {
            _ws?.Dispose();
        }
        catch
        {
            // 释放异常忽略
        }

        _ws = null;
    }
}
