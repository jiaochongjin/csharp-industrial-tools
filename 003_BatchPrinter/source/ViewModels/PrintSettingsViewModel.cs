using BatchPrinter.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BatchPrinter.ViewModels;

/// <summary>打印设置窗口视图模型：对设置的副本编辑，确认后由调用方写回。</summary>
public sealed partial class PrintSettingsViewModel : ObservableObject
{
    public PrintSettingsViewModel(PrintSettings source)
    {
        Settings = source;
    }

    public PrintSettings Settings { get; }

    public bool Result { get; private set; }

    public event EventHandler<bool>? CloseRequested;

    [RelayCommand]
    private void Confirm()
    {
        Result = true;
        CloseRequested?.Invoke(this, true);
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(this, false);
}