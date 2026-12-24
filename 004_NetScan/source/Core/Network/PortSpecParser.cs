namespace NetScan.Core.Network;

/// <summary>解析逗号/分号/空白分隔的端口列表，支持单端口与区间（例如 80,443,8000-8100）。</summary>
public static class PortSpecParser
{
    private static readonly char[] Separators = { ',', '，', ';', '；', '、', ' ', '\t', '\r', '\n' };

    public static IReadOnlyList<int> Parse(string? text)
    {
        string normalized = (text ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            throw new FormatException("请输入端口号或范围，例如 80,443,8000-8100");
        }

        var ports = new SortedSet<int>();
        foreach (string rawToken in normalized.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
        {
            string token = rawToken.Trim();
            if (token.Length == 0)
            {
                continue;
            }

            int dash = token.IndexOf('-');
            if (dash > 0)
            {
                if (dash != token.LastIndexOf('-'))
                {
                    throw new FormatException($"端口范围格式错误：{token}");
                }

                string startText = token[..dash].Trim();
                string endText = token[(dash + 1)..].Trim();
                if (!int.TryParse(startText, out int start) || !int.TryParse(endText, out int end))
                {
                    throw new FormatException($"端口范围格式错误：{token}");
                }

                ValidateSingle(start, token);
                ValidateSingle(end, token);
                if (start > end)
                {
                    throw new FormatException($"端口范围起止颠倒：{token}");
                }

                for (int port = start; port <= end; port++)
                {
                    ports.Add(port);
                }
            }
            else
            {
                if (!int.TryParse(token, out int port))
                {
                    throw new FormatException($"无效的端口号：{token}");
                }

                ValidateSingle(port, token);
                ports.Add(port);
            }
        }

        if (ports.Count == 0)
        {
            throw new FormatException("请输入端口号或范围，例如 80,443,8000-8100");
        }

        return ports.ToList();
    }

    private static void ValidateSingle(int port, string token)
    {
        if (port is < 1 or > 65535)
        {
            throw new FormatException($"端口超出范围（1~65535）：{token}");
        }
    }
}