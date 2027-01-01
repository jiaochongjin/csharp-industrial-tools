using NetPortDebug.Services;
using NetPortDebug.Services.Protocols.Http;

namespace NetPortDebug.Infrastructure.Protocols.Http;

/// <summary>HTTP 服务实现：包装静态 HttpClientAdapter，通过 IHttpService 接口注入 ViewModel。</summary>
public sealed class HttpClientService : IHttpService
{
    public Task<HttpResponse> SendAsync(
        string method,
        string url,
        IReadOnlyList<KeyValuePair<string, string>> headers,
        byte[] body,
        string? contentType,
        int timeoutMs,
        CancellationToken cancellationToken)
        => HttpClientAdapter.SendAsync(method, url, headers, body, contentType, timeoutMs, cancellationToken);
}
