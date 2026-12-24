namespace Fins.Core.Fins;

/// <summary>一次协议自检的结果。</summary>
public sealed record ProbeAttempt(
    string AreaName,
    bool Ok,
    ushort Value,
    string Detail);

/// <summary>
/// 协议自检：真机最常见的坑不是帧格式，而是「%M 到底落在哪个区」和「地址对不对」。
/// 这里用开源库分别读 D / W / CIO / H / A 五个区的字 0，哪个区读得通就是它。
/// 每组都用独立连接重做一次握手，互不影响。
/// </summary>
public static class ProtocolProbe
{
    private static readonly FinsMemoryArea[] Areas =
    {
        FinsMemoryArea.Dm,
        FinsMemoryArea.Work,
        FinsMemoryArea.Cio,
        FinsMemoryArea.Holding,
        FinsMemoryArea.Auxiliary
    };

    public static async Task<(IReadOnlyList<ProbeAttempt> Attempts, ProbeAttempt? Winner)> RunAsync(
        FinsOptions baseOptions,
        Action<string>? log = null,
        CancellationToken ct = default)
    {
        var attempts = new List<ProbeAttempt>();

        foreach (var area in Areas)
        {
            var attempt = await TryReadAsync(baseOptions, area, ct).ConfigureAwait(false);
            attempts.Add(attempt);
            log?.Invoke($"[自检] {attempt.AreaName} 字0 → {attempt.Detail}");
        }

        return (attempts, attempts.FirstOrDefault(a => a.Ok));
    }

    private static async Task<ProbeAttempt> TryReadAsync(FinsOptions baseOptions, FinsMemoryArea area, CancellationToken ct)
    {
        var options = baseOptions.Clone();
        options.Transport = FinsTransport.Tcp;
        options.TimeoutMs = Math.Min(baseOptions.TimeoutMs, 1500);

        using var client = new FinsClient(options);
        try
        {
            await client.ConnectAsync(ct).ConfigureAwait(false);
            var words = await client.ReadWordsAsync(area, 0, 1, ct).ConfigureAwait(false);
            return new ProbeAttempt(area.ToDisplayName(), true, words[0],
                $"通！首字=0x{words[0]:X4}（本机节点 {client.AssignedNode}、PLC 节点 {client.PlcNode}）");
        }
        catch (FinsException ex)
        {
            return new ProbeAttempt(area.ToDisplayName(), false, 0, ex.Message);
        }
        catch (Exception ex)
        {
            return new ProbeAttempt(area.ToDisplayName(), false, 0, ex.Message);
        }
    }
}
