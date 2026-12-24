using System.Windows;

namespace SinsegyeRteManager.Services;

/// <summary>剪贴板抽象：让 ViewModel 不直接依赖 WPF 剪贴板。</summary>
public interface IClipboardService
{
    void SetText(string text);
}

public sealed class ClipboardService : IClipboardService
{
    public void SetText(string text)
    {
        Clipboard.SetText(text);
    }
}