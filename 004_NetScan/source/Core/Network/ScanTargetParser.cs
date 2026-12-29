using System.Net;
using System.Net.Sockets;
using NetScan.Core.Models;

namespace NetScan.Core.Network;

/// <summary>
/// 解析自定义扫描目标。支持：
/// 1) CIDR：192.168.1.0/24
/// 2) 起止范围：192.168.1.1-192.168.1.254
/// 3) 通配：192.168.1.*（等价于 192.168.1.0/24）
/// 4) 单个 IP：192.168.1.50
/// 最多 65534 个地址（与 /16 上限一致）。
/// </summary>
public static class ScanTargetParser
{
    public const int MaxHostCount = 65534;

    public static bool TryParse(string? text, out ScanTargetInfo? target, out string error)
    {
        target = null;
        error = string.Empty;
        string input = (text ?? string.Empty).Trim();
        if (input.Length == 0)
        {
            error = "请输入目标网段或 IP 范围";
            return false;
        }

        // 1) CIDR
        int slash = input.IndexOf('/');
        if (slash >= 0)
        {
            string ipText = input[..slash].Trim();
            string prefixText = input[(slash + 1)..].Trim();
            if (!IPAddress.TryParse(ipText, out IPAddress? ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            {
                error = "CIDR 中的 IP 地址格式不正确";
                return false;
            }

            if (!int.TryParse(prefixText, out int prefix) || prefix < 0 || prefix > 32)
            {
                error = "CIDR 前缀长度需为 0~32 的整数";
                return false;
            }

            if (!TryFromCidr(ip, prefix, input, out target, out error))
            {
                return false;
            }

            return true;
        }

        // 2) 起止范围
        int dash = input.IndexOf('-');
        if (dash >= 0)
        {
            string startText = input[..dash].Trim();
            string endText = input[(dash + 1)..].Trim();
            if (!IPAddress.TryParse(startText, out IPAddress? startIp) || startIp.AddressFamily != AddressFamily.InterNetwork
                || !IPAddress.TryParse(endText, out IPAddress? endIp) || endIp.AddressFamily != AddressFamily.InterNetwork)
            {
                error = "起止范围中的 IP 地址格式不正确";
                return false;
            }

            uint start = SubnetCalculator.ToUInt32(startIp);
            uint end = SubnetCalculator.ToUInt32(endIp);
            if (end < start)
            {
                error = "结束 IP 不能小于起始 IP";
                return false;
            }

            long count = (long)end - start + 1;
            if (count > MaxHostCount)
            {
                error = $"目标范围共 {count:N0} 个地址，超过上限 {MaxHostCount:N0}，请缩小范围（最大 /16）";
                return false;
            }

            target = new ScanTargetInfo
            {
                DisplayName = "自定义目标范围",
                InputText = input,
                StartValue = start,
                EndValue = end,
                PrefixLength = -1,
                IsCustom = true
            };
            return true;
        }

        // 3) 通配：a.b.c.*
        if (input.EndsWith(".*", StringComparison.Ordinal))
        {
            string prefixText = input[..^2].Trim();
            string[] parts = prefixText.Split('.');
            if (parts.Length == 3 && parts.All(p => byte.TryParse(p, out _)))
            {
                if (!IPAddress.TryParse($"{prefixText}.0", out IPAddress? networkIp))
                {
                    error = "通配网段格式不正确";
                    return false;
                }

                if (!TryFromCidr(networkIp, 24, input, out target, out error))
                {
                    return false;
                }

                return true;
            }

            error = "通配网段仅支持 a.b.c.* 形式（如 192.168.1.*）";
            return false;
        }

        // 4) 单个 IP
        if (!IPAddress.TryParse(input, out IPAddress? single) || single.AddressFamily != AddressFamily.InterNetwork)
        {
            error = "目标格式不正确，支持 CIDR（192.168.1.0/24）、范围（192.168.1.1-192.168.1.254）、通配（192.168.1.*）或单个 IP";
            return false;
        }

        uint value = SubnetCalculator.ToUInt32(single);
        target = new ScanTargetInfo
        {
            DisplayName = "自定义目标范围",
            InputText = input,
            StartValue = value,
            EndValue = value,
            PrefixLength = -1,
            IsCustom = true
        };
        return true;
    }

    private static bool TryFromCidr(IPAddress ip, int prefix, string input, out ScanTargetInfo? target, out string error)
    {
        target = null;
        error = string.Empty;
        IPAddress mask = SubnetCalculator.GetMaskFromPrefix(prefix);
        if (!SubnetCalculator.TryCalculate(ip, mask, out SubnetRange range, out string rangeError))
        {
            error = rangeError;
            return false;
        }

        if (range.Count > MaxHostCount)
        {
            error = $"目标网段共 {range.Count:N0} 个可用地址，超过上限 {MaxHostCount:N0}，请缩小网段（最大 /16）";
            return false;
        }

        target = new ScanTargetInfo
        {
            DisplayName = "自定义目标范围",
            InputText = input,
            StartValue = range.Start,
            EndValue = range.End,
            PrefixLength = prefix,
            IsCustom = true
        };
        return true;
    }
}
