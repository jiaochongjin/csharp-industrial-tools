using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Codecs;
using NetPortDebug.Core.Models;
using NetPortDebug.Services.Protocols.Http;
using NetPortDebug.Services;

namespace NetPortDebug.ViewModels;

/// <summary>HTTP / WebSocket 页面模式。</summary>
public enum HttpWebSocketMode
{
    /// <summary>单次 HTTP 请求（无需长连接）。</summary>
    HttpRequest,

    /// <summary>WebSocket 长连接收发。</summary>
    WebSocket
}

/// <summary>HTTP / WebSocket 调试页：HTTP 请求响应、WebSocket 连接与消息收发。</summary>
public sealed partial class HttpWebSocketViewModel : ProtocolViewModelBase
{
    private const int MaxWsMessages = 500;
    private const int MaxRecordBodyBytes = 4096;

    private readonly IWebSocketService _wsAdapter;
    private readonly IHttpService _http;
    private CancellationTokenSource? _requestCts;
    private CancellationTokenSource? _wsSessionCts;
    private Task? _receiveTask;
    private byte[]? _lastResponseBody;
    private int _wsGeneration;
    private bool _disposed;

    public HttpWebSocketViewModel(IAppLogService log, IFrameLogService frames, IHttpService httpService, IWebSocketService wsService)
        : base("HTTP / WebSocket", log, frames)
    {
        _http = httpService;
        _wsAdapter = wsService;
        Modes = new[]
        {
            new OptionItem<HttpWebSocketMode>("HTTP 请求", HttpWebSocketMode.HttpRequest),
            new OptionItem<HttpWebSocketMode>("WebSocket", HttpWebSocketMode.WebSocket)
        };
        _selectedMode = Modes[0];

        Methods = new[]
        {
            new OptionItem<string>("GET", "GET"),
            new OptionItem<string>("POST", "POST"),
            new OptionItem<string>("PUT", "PUT"),
            new OptionItem<string>("DELETE", "DELETE"),
            new OptionItem<string>("PATCH", "PATCH")
        };
        _selectedMethod = Methods[0];
    }

    // ===== 模式切换 =====

    public IReadOnlyList<OptionItem<HttpWebSocketMode>> Modes { get; }

    public IReadOnlyList<OptionItem<string>> Methods { get; }

    public ObservableCollection<WsMessageRow> WsMessages { get; } = new();

    [ObservableProperty]
    private OptionItem<HttpWebSocketMode> _selectedMode;

    public bool IsHttpMode => SelectedMode.Value == HttpWebSocketMode.HttpRequest;

    public bool IsWebSocketMode => SelectedMode.Value == HttpWebSocketMode.WebSocket;

    partial void OnSelectedModeChanged(OptionItem<HttpWebSocketMode> value)
    {
        OnPropertyChanged(nameof(IsHttpMode));
        OnPropertyChanged(nameof(IsWebSocketMode));
        OnPropertyChanged(nameof(IsWsConnected));
        if (value.Value == HttpWebSocketMode.HttpRequest)
        {
            // 切回 HTTP 模式时关闭可能仍在保持的 WebSocket 连接。
            _ = CloseWebSocketAsync();
        }
    }

    // ===== HTTP 请求 =====

    [ObservableProperty]
    private OptionItem<string> _selectedMethod;

    [ObservableProperty]
    private string _url = "http://127.0.0.1:8080/";

    [ObservableProperty]
    private string _headersText = string.Empty;

    [ObservableProperty]
    private string _bodyText = string.Empty;

    [ObservableProperty]
    private string _timeoutText = "10000";

    [ObservableProperty]
    private bool _isPrettyJson = true;

    [ObservableProperty]
    private string _responseStatusText = string.Empty;

    [ObservableProperty]
    private string _elapsedText = string.Empty;

    [ObservableProperty]
    private string _responseHeadersText = string.Empty;

    [ObservableProperty]
    private string _responseBodyText = string.Empty;

    [ObservableProperty]
    private bool _isRequestBusy;

    public bool IsWsConnected => IsConnected && IsWebSocketMode;

    private bool CanSendHttp => IsHttpMode && !IsRequestBusy;

    private bool CanCancelRequest => IsRequestBusy;

    private bool CanSendWs => IsWsConnected;

    partial void OnIsPrettyJsonChanged(bool value)
    {
        if (_lastResponseBody is not null)
        {
            ResponseBodyText = FormatBody(_lastResponseBody);
        }
    }

    // ===== WebSocket =====

    [ObservableProperty]
    private string _wsUrl = "ws://127.0.0.1:8080/ws";

    [ObservableProperty]
    private string _wsHeadersText = string.Empty;

    [ObservableProperty]
    private string _sendText = string.Empty;

    [ObservableProperty]
    private bool _isHexSend;

    protected override void RefreshCommandStates()
    {
        if (!IsOnUiThread)
        {
            RunOnUi(RefreshCommandStates);
            return;
        }

        base.RefreshCommandStates();
        SendHttpRequestCommand.NotifyCanExecuteChanged();
        CancelRequestCommand.NotifyCanExecuteChanged();
        SendWsCommand.NotifyCanExecuteChanged();
    }

    // ===== 连接生命周期 =====

    protected override async Task ConnectCoreAsync()
    {
        if (IsHttpMode)
        {
            ValidateHttpUrl(Url);
            SetState(ConnectionState.Connected, "HTTP 请求就绪（无需长连接）");
            Frames.AddInfo("HTTP", Url.Trim(), "HTTP 请求模式就绪");
            return;
        }

        ValidateWsUrl(WsUrl);
        List<KeyValuePair<string, string>> headers = HttpHeaderParser.Parse(WsHeadersText);
        await _wsAdapter.ConnectAsync(WsUrl.Trim(), headers, CancellationToken.None);
        SetState(ConnectionState.Connected, $"已连接 {_wsAdapter.Remote}");
        Frames.AddInfo("WebSocket", _wsAdapter.Remote, "WebSocket 连接成功");

        _wsSessionCts = new CancellationTokenSource();
        int generation = ++_wsGeneration;
        _receiveTask = ReceiveLoopAsync(generation, _wsSessionCts.Token);
    }

    protected override async Task DisconnectCoreAsync()
    {
        CancelRequest();
        await CloseWebSocketAsync();
    }

    protected override void DisposeCore()
    {
        _disposed = true;
        CancelRequest();
        _wsSessionCts?.Cancel();
        _wsAdapter.Dispose();
    }

    private async Task CloseWebSocketAsync()
    {
        _wsSessionCts?.Cancel();
        _wsSessionCts?.Dispose();
        _wsSessionCts = null;
        _receiveTask = null;
        await _wsAdapter.DisconnectAsync(CancellationToken.None);
        OnPropertyChanged(nameof(IsWsConnected));
    }

    // ===== HTTP 请求 =====

    [RelayCommand(CanExecute = nameof(CanSendHttp))]
    private async Task SendHttpRequestAsync()
    {
        ValidateHttpUrl(Url);
        if (!int.TryParse(TimeoutText.Trim(), out int timeoutMs) || timeoutMs < 100)
        {
            throw new InvalidOperationException("超时时间必须是不小于 100 ms 的整数。");
        }

        string method = SelectedMethod.Value;
        string url = Url.Trim();
        List<KeyValuePair<string, string>> headers = HttpHeaderParser.Parse(HeadersText);
        byte[] body = BodyText.Length > 0 ? ValueCodec.EncodeText(BodyText) : Array.Empty<byte>();

        _requestCts = new CancellationTokenSource();
        IsRequestBusy = true;
        RefreshCommandStates();

        try
        {
            HttpResponse response = await _http
                .SendAsync(method, url, headers, body, null, timeoutMs, _requestCts.Token)
                ;

            Frames.AddFrame("HTTP", FrameDirection.Send, url, body, $"{method} {url}");
            byte[] recordBody = response.BodyBytes.Length <= MaxRecordBodyBytes
                ? response.BodyBytes
                : response.BodyBytes[..MaxRecordBodyBytes];
            Frames.AddFrame("HTTP", FrameDirection.Receive, url, recordBody,
                $"{response.StatusCode} {response.ReasonPhrase}");

            ResponseStatusText = $"{response.StatusCode} {response.ReasonPhrase}".Trim();
            ElapsedText = $"{response.ElapsedMs} ms";
            ResponseHeadersText = string.Join("\n", response.Headers.Select(h => $"{h.Key}: {h.Value}"));
            _lastResponseBody = response.BodyBytes;
            ResponseBodyText = FormatBody(response.BodyBytes);

            Info($"{method} {url} → {response.StatusCode} {response.ReasonPhrase}（{response.ElapsedMs} ms）");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            ResponseStatusText = "请求失败";
            ElapsedText = string.Empty;
            ResponseHeadersText = string.Empty;
            ResponseBodyText = string.Empty;
            _lastResponseBody = null;
            Error($"HTTP 请求失败：{msg}");
            Frames.AddInfo("HTTP", url, $"请求失败：{msg}", isError: true);
        }
        finally
        {
            _requestCts?.Dispose();
            _requestCts = null;
            IsRequestBusy = false;
            RefreshCommandStates();
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancelRequest))]
    private void CancelRequest() => _requestCts?.Cancel();

    // ===== WebSocket 收发 =====

    [RelayCommand(CanExecute = nameof(CanSendWs))]
    private async Task SendWsAsync()
    {
        byte[] payload;
        try
        {
            payload = IsHexSend ? ValueCodec.ParseHex(SendText) : ValueCodec.EncodeText(SendText);
        }
        catch (Exception ex)
        {
            Warn("发送内容格式错误：" + ex.Message);
            return;
        }

        if (payload.Length == 0)
        {
            Warn("发送内容为空。");
            return;
        }

        try
        {
            await _wsAdapter.SendAsync(payload, !IsHexSend, CancellationToken.None);
            AddMessage("TX", payload, !IsHexSend);
            Frames.AddFrame("WebSocket", FrameDirection.Send, _wsAdapter.Remote, payload, $"{payload.Length} B");
            Debug($"WebSocket 发送 {payload.Length} 字节");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            Error($"WebSocket 发送失败：{msg}");
            Frames.AddInfo("WebSocket", _wsAdapter.Remote, $"发送失败：{msg}", isError: true);
        }
    }

    [RelayCommand]
    private void ClearWsMessages() => WsMessages.Clear();

    private async Task ReceiveLoopAsync(int generation, CancellationToken token)
    {
        try
        {
            await _wsAdapter.ReceiveLoopAsync(async (bytes, isText) =>
            {
                RunOnUi(() => AddMessage("RX", bytes, isText));
                Frames.AddFrame("WebSocket", FrameDirection.Receive, _wsAdapter.Remote, bytes, $"{bytes.Length} B");
                await Task.CompletedTask;
            }, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            RunOnUi(() =>
            {
                if (generation == _wsGeneration && !_disposed)
                {
                    Warn("WebSocket 接收异常：" + msg);
                }
            });
            return;
        }

        // 对端关闭或接收循环结束。
        RunOnUi(() =>
        {
            if (generation != _wsGeneration || State != ConnectionState.Connected)
            {
                return;
            }

            _ = CloseWebSocketAsync();
            SetState(ConnectionState.Disconnected, "对端已关闭 WebSocket 连接");
            Warn("对端已关闭 WebSocket 连接");
        });
    }

    private void AddMessage(string direction, byte[] payload, bool isText)
    {
        string content = isText ? ValueCodec.DecodeText(payload) : ValueCodec.ToAscii(payload);
        WsMessages.Add(new WsMessageRow(direction, payload.Length, content, ValueCodec.ToHex(payload), isText));
        while (WsMessages.Count > MaxWsMessages)
        {
            WsMessages.RemoveAt(0);
        }
    }

    // ===== 内部辅助 =====

    private string FormatBody(byte[] body)
    {
        string text = ValueCodec.DecodeText(body);
        if (!IsPrettyJson)
        {
            return text;
        }

        string trimmed = text.TrimStart();
        if (trimmed is not ['{', '['])
        {
            return text;
        }

        try
        {
            using var doc = JsonDocument.Parse(text);
            return JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException)
        {
            return text;
        }
    }

    private static void ValidateHttpUrl(string? url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != "http" && uri.Scheme != "https"))
        {
            throw new InvalidOperationException("URL 必须以 http:// 或 https:// 开头，例如 http://127.0.0.1:8080/。");
        }
    }

    private static void ValidateWsUrl(string? url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != "ws" && uri.Scheme != "wss"))
        {
            throw new InvalidOperationException("URL 必须以 ws:// 或 wss:// 开头，例如 ws://127.0.0.1:8080/ws。");
        }
    }
}

/// <summary>WebSocket 消息记录行：时间、方向、长度、文本内容与 Hex。</summary>
public sealed class WsMessageRow
{
    public WsMessageRow(string direction, int length, string content, string hex, bool isText)
    {
        TimeText = DateTime.Now.ToString("HH:mm:ss.fff");
        DirectionText = direction;
        LengthText = $"{length} B";
        ContentText = content;
        HexText = hex;
        KindText = isText ? "文本" : "二进制";
    }

    public string TimeText { get; }

    public string DirectionText { get; }

    public bool IsTx => string.Equals(DirectionText, "TX", StringComparison.Ordinal);

    public string LengthText { get; }

    public string ContentText { get; }

    public string HexText { get; }

    public string KindText { get; }
}
