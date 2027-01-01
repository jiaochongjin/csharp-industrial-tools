using System.Diagnostics;
using System.Net.Http;

using NetPortDebug.Services.Protocols.Http;

namespace NetPortDebug.Infrastructure.Protocols.Http;

/// <summary>
/// HTTP 请求适配器：复用静态 <see cref="HttpClient"/>，按请求 linked CTS 控制超时。
/// 仅使用 .NET 内置类型，不引入第三方 HTTP 库。
/// </summary>
public static class HttpClientAdapter
{
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = true,
        UseCookies = false
    })
    {
        // 超时由每次请求的 linked CTS 控制，避免 HttpClient 全局超时覆盖。
        Timeout = Timeout.InfiniteTimeSpan
    };

    /// <summary>发送一次 HTTP 请求并返回状态码、响应头与响应体原始字节。</summary>
    public static async Task<HttpResponse> SendAsync(
        string method,
        string url,
        IReadOnlyList<KeyValuePair<string, string>> headers,
        byte[] body,
        string? contentType,
        int timeoutMs,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url);

        string? effectiveContentType = contentType;
        foreach (KeyValuePair<string, string> header in headers)
        {
            if (string.Equals(header.Key, "Host", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(header.Key, "Content-Type", StringComparison.OrdinalIgnoreCase))
            {
                effectiveContentType = header.Value;
                continue;
            }

            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        if (body.Length > 0)
        {
            var content = new ByteArrayContent(body);
            if (!string.IsNullOrWhiteSpace(effectiveContentType))
            {
                content.Headers.TryAddWithoutValidation("Content-Type", effectiveContentType);
            }

            request.Content = content;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(TimeSpan.FromMilliseconds(timeoutMs));

        var stopwatch = Stopwatch.StartNew();
        try
        {
            using HttpResponseMessage response = await Client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token)
                .ConfigureAwait(false);

            byte[] bodyBytes = await response.Content.ReadAsByteArrayAsync(linked.Token).ConfigureAwait(false);
            stopwatch.Stop();

            var responseHeaders = response.Headers
                .Concat(response.Content.Headers)
                .Select(h => new KeyValuePair<string, string>(h.Key, string.Join(", ", h.Value)))
                .ToList();

            return new HttpResponse
            {
                StatusCode = (int)response.StatusCode,
                ReasonPhrase = response.ReasonPhrase ?? string.Empty,
                ElapsedMs = stopwatch.ElapsedMilliseconds,
                Headers = responseHeaders,
                BodyBytes = bodyBytes
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new InvalidOperationException($"请求超时（{timeoutMs} ms 内未收到响应）。请检查 URL、端口、网络连通性与服务端是否可用。");
        }
    }
}
