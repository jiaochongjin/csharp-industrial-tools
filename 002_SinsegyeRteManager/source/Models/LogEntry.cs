namespace SinsegyeRteManager.Models;

/// <summary>日志条目的类型，决定它在终端里的颜色。</summary>
public enum LogKind
{
    /// <summary>普通提示信息。</summary>
    Info,

    /// <summary>即将执行的命令行。</summary>
    Command,

    /// <summary>远程命令的标准输出。</summary>
    Output,

    /// <summary>标准错误 / 错误提示。</summary>
    Error,

    /// <summary>成功完成的结论行。</summary>
    Success,

    /// <summary>排查建议。</summary>
    Hint
}

/// <summary>终端里的一行日志。</summary>
public sealed class LogEntry
{
    public LogEntry(string text, LogKind kind)
    {
        Text = text;
        Kind = kind;
    }

    public string Text { get; }

    public LogKind Kind { get; }
}