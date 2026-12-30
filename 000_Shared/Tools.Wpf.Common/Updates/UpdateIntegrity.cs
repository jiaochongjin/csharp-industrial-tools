namespace Tools.Wpf.Common.Updates;

/// <summary>更新包完整性相关的公共处理。</summary>
internal static class UpdateIntegrity
{
    /// <summary>
    /// 规范化 GitHub Release 资产 digest / 调用方传入的 SHA256：
    /// 允许带 "sha256:" 前缀与大小写差异；不是 64 位十六进制时返回 null。
    /// </summary>
    public static string? NormalizeSha256(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string text = value.Trim();
        if (text.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            text = text[7..].Trim();
        }

        if (text.Length != 64)
        {
            return null;
        }

        foreach (char c in text)
        {
            if (!Uri.IsHexDigit(c))
            {
                return null;
            }
        }

        return text.ToLowerInvariant();
    }
}