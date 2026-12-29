using System.IO;
using BatchPrinter.Core.Printing;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BatchPrinter.Core.Models;

public enum PrintStatus
{
    Pending,
    Printing,
    Printed,
    Failed
}

/// <summary>批量打印列表中的一个待打印文档。</summary>
public sealed partial class PrintJobItem : ObservableObject
{
    public PrintJobItem(string filePath, string? sourceFolder = null)
    {
        FilePath = filePath;
        SourceFolder = sourceFolder;
        FileName = Path.GetFileName(filePath);
        var fi = new FileInfo(filePath);
        ModifiedTime = fi.Exists ? fi.LastWriteTime : DateTime.MinValue;
        Extension = Path.GetExtension(filePath).ToLowerInvariant();
        Kind = DocumentFormat.GetKind(filePath);
    }

    public string FilePath { get; }

    /// <summary>通过“添加文件夹”加入时记录所属文件夹，用于按文件夹插入空白分隔页；单独添加的文档为 null。</summary>
    public string? SourceFolder { get; }

    public string FileName { get; }
    public string Extension { get; }
    public DateTime ModifiedTime { get; }
    public DocumentKind Kind { get; }

    /// <summary>列表序号（从 1 开始，随增删重排）。</summary>
    [ObservableProperty]
    private int _index;

    /// <summary>是否勾选参与打印。</summary>
    [ObservableProperty]
    private bool _isSelected = true;

    [ObservableProperty]
    private PrintStatus _status = PrintStatus.Pending;

    [ObservableProperty]
    private string? _message;

    public bool IsPrinting => Status == PrintStatus.Printing;
    public bool IsPrinted => Status == PrintStatus.Printed;
    public bool IsFailed => Status == PrintStatus.Failed;
    public string ToolTipText => string.IsNullOrEmpty(Message) ? FilePath : $"{FilePath}\n{Message}";

    public bool IsPdf => Kind == DocumentKind.Pdf;
    public bool IsImage => Kind == DocumentKind.Image;

    /// <summary>状态文字（与图标一起表达状态，不只靠颜色）。</summary>
    public string StatusText => Status switch
    {
        PrintStatus.Printing => "打印中",
        PrintStatus.Printed => "已打印",
        PrintStatus.Failed => "失败",
        _ => string.Empty
    };

    partial void OnStatusChanged(PrintStatus value)
    {
        OnPropertyChanged(nameof(IsPrinting));
        OnPropertyChanged(nameof(IsPrinted));
        OnPropertyChanged(nameof(IsFailed));
        OnPropertyChanged(nameof(StatusText));
    }

    partial void OnMessageChanged(string? value) => OnPropertyChanged(nameof(ToolTipText));
}