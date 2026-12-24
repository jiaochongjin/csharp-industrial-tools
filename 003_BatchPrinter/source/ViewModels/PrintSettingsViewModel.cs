using BatchPrinter.Models;
using BatchPrinter.Mvvm;

namespace BatchPrinter.ViewModels;

public sealed class PrintSettingsViewModel : ObservableObject
{
    public PrintSettingsViewModel(PrintSettings source)
    {
        Settings = source;
        ConfirmCommand = new RelayCommand(() => { Result = true; CloseRequested?.Invoke(this, true); });
        CancelCommand = new RelayCommand(() => CloseRequested?.Invoke(this, false));
    }

    public PrintSettings Settings { get; }
    public bool Result { get; private set; }

    public RelayCommand ConfirmCommand { get; }
    public RelayCommand CancelCommand { get; }

    public event EventHandler<bool>? CloseRequested;
}