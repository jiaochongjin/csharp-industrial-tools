namespace NetPortDebug.Infrastructure.Protocols.Http;

/// <summary>HTTP 响应（适配器内与 VM 解耦）。</summary>
public sealed class HttpResponse
{
    /// <summary>状态码（如 200）。</summary>
    public int StatusCode { get; init; }

    /// <summary>状态短语（如 OK）。</summary>
    public string ReasonPhrase { get; init; } = string.Empty;

    /// <summary>耗时毫秒。</summary>
    public long ElapsedMs { get; init; }

    /// <summary>响应头（原始顺序）。</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Headers { get; init; } = Array.Empty<KeyValuePair<string, string>>();

    /// <summary>响应体原始字节。</summary>
    public byte[] BodyBytes { get; init; } = Array.Empty<byte>();
}

/// <summary>请求 / 消息头解析：每行 <c>Key: Value</c>，忽略空行与 # 注释行。</summary>
public static class HttpHeaderParser
{
    public static List<KeyValuePair<string, string>> Parse(string? text)
    {
        var headers = new List<KeyValuePair<string, string>>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return headers;
        }

        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }

            int colon = line.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            headers.Add(new KeyValuePair<string, string>(line[..colon].Trim(), line[(colon + 1)..].Trim()));
        }

        return headers;
    }
}
