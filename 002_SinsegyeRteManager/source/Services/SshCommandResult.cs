namespace SinsegyeRteManager.Services;

/// <summary>
/// 一条远程命令的执行结果。
/// </summary>
/// <param name="Command">实际执行的命令文本。</param>
/// <param name="ExitCode">退出码，0 表示成功。</param>
/// <param name="Output">标准输出（已剔除内部退出码标记）。</param>
/// <param name="Error">标准错误输出。</param>
/// <param name="Duration">执行耗时。</param>
public sealed record SshCommandResult(
    string Command,
    int ExitCode,
    string Output,
    string Error,
    TimeSpan Duration)
{
    public bool Success => ExitCode == 0;

    public IReadOnlyList<string> OutputLines => SplitLines(Output);

    public IReadOnlyList<string> ErrorLines => SplitLines(Error);

    private static IReadOnlyList<string> SplitLines(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<string>();
        }

        return text.Replace("\r\n", "\n")
                   .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                   .Select(line => line.TrimEnd())
                   .Where(line => line.Length > 0)
                   .ToList();
    }
}
