using System.IO;
using BatchPrinter.Mvvm;

namespace BatchPrinter.Models;

public enum PrintStatus
{
    Pending,
    Printing,
    Printed,
    Failed
}

public sealed class PrintJobItem : ObservableObject
{
    private int _index;
    private bool _isSelected = true;
    private PrintStatus _status = PrintStatus.Pending;
    private string? _message;

    public PrintJobItem(string filePath, string? sourceFolder = null)
    {
        FilePath = filePath;
        SourceFolder = sourceFolder;
        FileName = Path.GetFileName(filePath);
        var fi = new FileInfo(filePath);
        ModifiedTime = fi.Exists ? fi.LastWriteTime : DateTime.MinValue;
        Extension = Path.GetExtension(filePath).ToLowerInvariant();
    }

    public string FilePath { get; }
    /// <summary>通过“添加文件夹”加入时记录所属文件夹，用于按文件夹插入空白分隔页；单独添加的文档为 null。</summary>
    public string? SourceFolder { get; }
    public string FileName { get; }
    public string Extension { get; }
    public DateTime ModifiedTime { get; }

    public int Index
    {
        get => _index;
        set => SetProperty(ref _index, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public PrintStatus Status
    {
        get => _status;
        set
        {
            if (!SetProperty(ref _status, value)) return;
            OnPropertyChanged(nameof(IsPrinting));
            OnPropertyChanged(nameof(IsPrinted));
            OnPropertyChanged(nameof(IsFailed));
        }
    }

    public string? Message
    {
        get => _message;
        set
        {
            if (SetProperty(ref _message, value)) OnPropertyChanged(nameof(ToolTipText));
        }
    }

    public bool IsPrinting => Status == PrintStatus.Printing;
    public bool IsPrinted => Status == PrintStatus.Printed;
    public bool IsFailed => Status == PrintStatus.Failed;
    public string ToolTipText => string.IsNullOrEmpty(Message) ? FilePath : $"{FilePath}\n{Message}";

    public bool IsPdf => Extension == ".pdf";
    public bool IsImage => Extension is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff";
}