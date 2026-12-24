using Fins.Core.Fins;
using Fins.Core.Tags;

namespace Fins.Core.Plc;

/// <summary>
/// PLC 变量访问层：把“变量名 + 数据类型”翻译成 FINS 字/位读写，
/// 上层（WPF 界面、后台服务、测试序列）都只面对变量名。
/// </summary>
public sealed class OmronPlcChannel : IDisposable
{
    private readonly FinsClient _client;

    public OmronPlcChannel(TagCatalog catalog, FinsOptions options)
    {
        Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        Options = options ?? throw new ArgumentNullException(nameof(options));
        _client = new FinsClient(options);
        _client.Trace += (_, message) => Log?.Invoke(this, message);
    }

    public TagCatalog Catalog { get; }

    public FinsOptions Options { get; }

    public FinsClient Client => _client;

    public bool IsConnected => _client.IsConnected;

    public event EventHandler<string>? Log;

    #region 连接

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        RaiseLog($"连接 {Options.EndpointText}，目标节点 {Options.DestinationNode} …");
        await _client.ConnectAsync(ct).ConfigureAwait(false);
        RaiseLog($"连接成功，源节点 {_client.AssignedNode}。");
    }

    public void Disconnect()
    {
        _client.Disconnect();
        RaiseLog("已断开连接。");
    }

    public async Task DisconnectAsync()
    {
        await _client.DisconnectAsync().ConfigureAwait(false);
        RaiseLog("已断开连接。");
    }

    #endregion

    #region 变量读写

    /// <summary>读一个变量；异常被转换成失败快照，不会抛出。</summary>
    public async Task<TagSnapshot> ReadTagAsync(PlcTag tag, CancellationToken ct = default)
    {
        if (tag.IsInternal)
        {
            return TagSnapshot.Failure(tag, "内部变量，无 FINS 地址");
        }

        try
        {
            object value;
            if (tag.DataType == PlcDataType.Bool)
            {
                var bits = await _client.ReadBitsAsync(tag.Area, tag.WordAddress, tag.BitPosition, 1, ct).ConfigureAwait(false);
                value = bits[0];
            }
            else
            {
                int words = tag.WordCount;
                var raw = await _client.ReadWordsAsync(tag.Area, tag.WordAddress, words, ct).ConfigureAwait(false);
                value = Decode(tag, raw);
            }

            return TagSnapshot.Success(tag, value);
        }
        catch (Exception ex)
        {
            return TagSnapshot.Failure(tag, ex.Message);
        }
    }

    /// <summary>按变量表顺序读取全部可读变量。</summary>
    public async Task<IReadOnlyList<TagSnapshot>> ReadAllAsync(CancellationToken ct = default)
    {
        var result = new List<TagSnapshot>();
        foreach (var tag in Catalog.ReadableTags)
        {
            ct.ThrowIfCancellationRequested();
            result.Add(await ReadTagAsync(tag, ct).ConfigureAwait(false));
        }

        if (!_client.IsConnected)
        {
            RaiseLog("读取中断：FINS 连接已断开。");
        }

        return result;
    }

    /// <summary>写一个变量。数组请传对应类型的数组。</summary>
    public async Task WriteTagAsync(PlcTag tag, object? value, CancellationToken ct = default)
    {
        if (tag.IsInternal)
        {
            throw new InvalidOperationException($"变量 {tag.Name} 是内部变量，无法通过 FINS 写入。");
        }

        if (tag.DataType == PlcDataType.Bool)
        {
            await _client.WriteBitAsync(tag.Area, tag.WordAddress, tag.BitPosition, ToBool(value), ct).ConfigureAwait(false);
            return;
        }

        var words = Encode(tag, value);
        await _client.WriteWordsAsync(tag.Area, tag.WordAddress, words, ct).ConfigureAwait(false);
    }

    /// <summary>按钮类变量：写 TRUE → 保持 → 写 FALSE。</summary>
    public async Task PulseAsync(PlcTag tag, int holdMs = 200, CancellationToken ct = default)
    {
        await WriteTagAsync(tag, true, ct).ConfigureAwait(false);
        await Task.Delay(Math.Max(1, holdMs), ct).ConfigureAwait(false);
        await WriteTagAsync(tag, false, ct).ConfigureAwait(false);
    }

    /// <summary>按变量名写（供命令行/脚本使用）。</summary>
    public async Task WriteByNameAsync(string tagName, string valueText, CancellationToken ct = default)
    {
        var tag = Catalog.Find(tagName) ?? throw new ArgumentException($"变量表中不存在 {tagName}");
        object value = ParseValue(tag, valueText);
        await WriteTagAsync(tag, value, ct).ConfigureAwait(false);
    }

    #endregion

    #region 原始诊断读写

    /// <summary>按区域+字地址原始读取，用于核对变量地址映射。</summary>
    public async Task<(ushort[] Words, string Hex)> ReadRawAsync(FinsMemoryArea area, int wordAddress, int count, CancellationToken ct = default)
    {
        var words = await _client.ReadWordsAsync(area, wordAddress, count, ct).ConfigureAwait(false);
        return (words, OmronValueCodec.ToHex(words));
    }

    /// <summary>按区域+字地址原始写一个字。</summary>
    public Task WriteRawWordAsync(FinsMemoryArea area, int wordAddress, ushort value, CancellationToken ct = default) =>
        _client.WriteWordsAsync(area, wordAddress, new[] { value }, ct);

    #endregion

    #region 类型转换

    private static object Decode(PlcTag tag, ushort[] words)
    {
        if (!tag.IsArray)
        {
            return tag.DataType switch
            {
                PlcDataType.Int16 => unchecked((short)words[0]),
                PlcDataType.Word => words[0],
                PlcDataType.Int32 => OmronValueCodec.DecodeInt32(words),
                PlcDataType.DWord => unchecked((uint)OmronValueCodec.DecodeInt32(words)),
                PlcDataType.Real => OmronValueCodec.DecodeReal(words),
                PlcDataType.LReal => OmronValueCodec.DecodeLReal(words),
                _ => words[0]
            };
        }

        return tag.DataType switch
        {
            PlcDataType.Int16 => Enumerable.Range(0, tag.ArrayLength).Select(i => unchecked((short)words[i])).ToArray(),
            PlcDataType.Word => words.Take(tag.ArrayLength).ToArray(),
            PlcDataType.Int32 => Enumerable.Range(0, tag.ArrayLength).Select(i => OmronValueCodec.DecodeInt32(words, i * 2)).ToArray(),
            PlcDataType.DWord => Enumerable.Range(0, tag.ArrayLength).Select(i => unchecked((uint)OmronValueCodec.DecodeInt32(words, i * 2))).ToArray(),
            PlcDataType.Real => Enumerable.Range(0, tag.ArrayLength).Select(i => OmronValueCodec.DecodeReal(words, i * 2)).ToArray(),
            PlcDataType.LReal => Enumerable.Range(0, tag.ArrayLength).Select(i => OmronValueCodec.DecodeLReal(words, i * 4)).ToArray(),
            _ => words
        };
    }

    private static ushort[] Encode(PlcTag tag, object? value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value), "写入值为空。");
        }

        if (tag.IsArray)
        {
            return EncodeArray(tag, value);
        }

        return tag.DataType switch
        {
            PlcDataType.Int16 => new[] { unchecked((ushort)ToInt32(value)) },
            PlcDataType.Word => new[] { unchecked((ushort)ToInt32(value)) },
            PlcDataType.Int32 => OmronValueCodec.EncodeInt32(ToInt32(value)),
            PlcDataType.DWord => OmronValueCodec.EncodeInt32(unchecked((int)ToUInt32(value))),
            PlcDataType.Real => OmronValueCodec.EncodeReal((float)ToDouble(value)),
            PlcDataType.LReal => OmronValueCodec.EncodeLReal(ToDouble(value)),
            _ => throw new NotSupportedException($"不支持的数据类型 {tag.DataType}")
        };
    }

    private static ushort[] EncodeArray(PlcTag tag, object value)
    {
        double[] values = value switch
        {
            double[] d => d,
            float[] f => f.Select(x => (double)x).ToArray(),
            int[] i => i.Select(x => (double)x).ToArray(),
            short[] s => s.Select(x => (double)x).ToArray(),
            string text => text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => double.Parse(x.Trim())).ToArray(),
            _ => throw new ArgumentException($"变量 {tag.Name} 是数组，写入值需为数组或逗号分隔文本。")
        };

        if (values.Length != tag.ArrayLength)
        {
            throw new ArgumentException($"变量 {tag.Name} 需要 {tag.ArrayLength} 个元素，实际 {values.Length} 个。");
        }

        var words = new List<ushort>(tag.WordCount);
        foreach (double item in values)
        {
            switch (tag.DataType)
            {
                case PlcDataType.LReal:
                    words.AddRange(OmronValueCodec.EncodeLReal(item));
                    break;
                case PlcDataType.Real:
                    words.AddRange(OmronValueCodec.EncodeReal((float)item));
                    break;
                case PlcDataType.Int32:
                    words.AddRange(OmronValueCodec.EncodeInt32((int)item));
                    break;
                case PlcDataType.Int16:
                case PlcDataType.Word:
                    words.Add(unchecked((ushort)(int)item));
                    break;
                default:
                    throw new NotSupportedException($"数组类型 {tag.DataType} 暂不支持写入。");
            }
        }

        return words.ToArray();
    }

    private static object ParseValue(PlcTag tag, string text)
    {
        text = text.Trim();
        if (tag.DataType == PlcDataType.Bool)
        {
            return text is "1" or "true" or "TRUE" or "True" or "on" or "ON";
        }

        if (tag.IsArray)
        {
            return text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => double.Parse(x.Trim()))
                .ToArray();
        }

        return tag.DataType switch
        {
            PlcDataType.LReal or PlcDataType.Real => double.Parse(text),
            _ => (int)double.Parse(text)
        };
    }

    private static bool ToBool(object? value) => value switch
    {
        bool b => b,
        null => false,
        string s => s is "1" or "true" or "TRUE" or "True" or "on" or "ON",
        _ => Convert.ToBoolean(value)
    };

    private static double ToDouble(object value) => Convert.ToDouble(value);

    private static int ToInt32(object value) => (int)Convert.ToDouble(value);

    private static uint ToUInt32(object value) => (uint)Convert.ToDouble(value);

    #endregion

    private void RaiseLog(string message) => Log?.Invoke(this, message);

    public void Dispose() => _client.Dispose();
}
