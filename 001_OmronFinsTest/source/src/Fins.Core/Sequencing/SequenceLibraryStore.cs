using System.Text;
using System.Text.Json;

namespace Fins.Core.Sequencing;

/// <summary>
/// 测试序列库持久化：用户创建或打开的测试序列路径保存在 config/test-sequence-library.json，
/// 新建的序列文件默认放在 config/sequences/ 下。启动时按清单 + 目录扫描恢复卡片列表。
/// </summary>
public static class SequenceLibraryStore
{
    public const string SequencesFolderName = "sequences";
    public const string IndexFileName = "test-sequence-library.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string GetSequencesDirectory(string configDirectory) =>
        Path.Combine(configDirectory, SequencesFolderName);

    public static string GetIndexPath(string configDirectory) =>
        Path.Combine(configDirectory, IndexFileName);

    /// <summary>读取清单中记录的序列路径（相对路径按配置目录解析），忽略空项与格式错误。</summary>
    public static IReadOnlyList<string> LoadPaths(string configDirectory)
    {
        string indexPath = GetIndexPath(configDirectory);
        if (!File.Exists(indexPath))
        {
            return Array.Empty<string>();
        }

        try
        {
            var index = JsonSerializer.Deserialize<SequenceLibraryIndex>(File.ReadAllText(indexPath), JsonOptions);
            if (index?.Paths is null)
            {
                return Array.Empty<string>();
            }

            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string item in index.Paths)
            {
                if (string.IsNullOrWhiteSpace(item))
                {
                    continue;
                }

                string full = ResolveStoredPath(configDirectory, item.Trim());
                if (seen.Add(full))
                {
                    result.Add(full);
                }
            }

            return result;
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>把序列路径写入清单；位于配置目录内的路径保存为相对路径，便于整体拷贝软件目录。</summary>
    public static void SavePaths(string configDirectory, IEnumerable<string> paths)
    {
        string indexPath = GetIndexPath(configDirectory);
        string? directory = Path.GetDirectoryName(indexPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var stored = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in paths)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            string full = Path.GetFullPath(path);
            if (!seen.Add(full))
            {
                continue;
            }

            stored.Add(ToStoredPath(configDirectory, full));
        }

        var index = new SequenceLibraryIndex { Paths = stored };
        File.WriteAllText(indexPath, JsonSerializer.Serialize(index, JsonOptions), new UTF8Encoding(false));
    }

    public static string ToStoredPath(string configDirectory, string fullPath)
    {
        string configFull = Path.GetFullPath(configDirectory);
        string relative = Path.GetRelativePath(configFull, Path.GetFullPath(fullPath));
        if (Path.IsPathRooted(relative) || relative == ".." ||
            relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            relative.StartsWith("../", StringComparison.Ordinal))
        {
            return Path.GetFullPath(fullPath);
        }

        // 清单统一保存为 POSIX 风格相对路径，Windows 与 Linux 共用同一份 config 目录时不混淆分隔符。
        return relative.Replace(Path.DirectorySeparatorChar, '/').Replace('\\', '/');
    }

    public static string ResolveStoredPath(string configDirectory, string storedPath) =>
        Path.IsPathRooted(storedPath)
            ? Path.GetFullPath(storedPath)
            : Path.GetFullPath(Path.Combine(Path.GetFullPath(configDirectory), storedPath));

    /// <summary>取下一个未占用的轴代号：A、B、C……Z、AA、AB……（与已有序列代号不区分大小写）。</summary>
    public static string NextAxisCode(IEnumerable<string> usedCodes)
    {
        var used = new HashSet<string>(
            usedCodes.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim().ToUpperInvariant()),
            StringComparer.OrdinalIgnoreCase);

        for (int i = 1; ; i++)
        {
            string code = ToLetters(i);
            if (!used.Contains(code))
            {
                return code;
            }
        }
    }

    private static string ToLetters(int index)
    {
        var sb = new StringBuilder();
        while (index > 0)
        {
            index--;
            sb.Insert(0, (char)('A' + index % 26));
            index /= 26;
        }

        return sb.ToString();
    }

    /// <summary>在 config/sequences/ 下为新建序列生成不冲突的 JSON 文件路径。</summary>
    public static string CreateSequenceFilePath(string configDirectory, string axisCode, string title, IEnumerable<string>? reservedPaths = null)
    {
        string directory = GetSequencesDirectory(configDirectory);
        Directory.CreateDirectory(directory);

        string stem = SanitizeFileName(title);
        if (string.IsNullOrWhiteSpace(stem))
        {
            stem = $"轴{axisCode}测试序列";
        }

        var reserved = new HashSet<string>(
            (reservedPaths ?? Enumerable.Empty<string>())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(Path.GetFullPath),
            StringComparer.OrdinalIgnoreCase);

        string candidate = Path.Combine(directory, stem + ".json");
        int suffix = 2;
        while (File.Exists(candidate) || reserved.Contains(Path.GetFullPath(candidate)))
        {
            candidate = Path.Combine(directory, $"{stem}-{suffix}.json");
            suffix++;
        }

        return candidate;
    }

    private static string SanitizeFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        var invalid = new HashSet<char>(Path.GetInvalidFileNameChars());
        var sb = new StringBuilder(name.Length);
        foreach (char ch in name.Trim())
        {
            if (ch < 32 || invalid.Contains(ch))
            {
                sb.Append('_');
            }
            else
            {
                sb.Append(ch);
            }
        }

        string result = sb.ToString().Trim().TrimEnd('.');
        return result.Length > 80 ? result[..80].Trim() : result;
    }

    private sealed class SequenceLibraryIndex
    {
        public List<string> Paths { get; set; } = new();
    }
}
