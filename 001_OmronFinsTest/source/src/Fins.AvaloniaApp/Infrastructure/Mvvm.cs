using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Fins.AvaloniaApp.Infrastructure;

/// <summary>Avalonia 下的命令刷新中枢：替代 WPF CommandManager，属性变化时统一通知按钮重新评估 CanExecute。</summary>
public static class CommandRequery
{
    public static event EventHandler? Refreshed;

    public static void Refresh() => Refreshed?.Invoke(null, EventArgs.Empty);
}

/// <summary>MVVM 基类：属性变更通知；属性变化后自动刷新所有命令的可用状态。</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        CommandRequery.Refresh();
    }
}

/// <summary>同步命令，CanExecute 随属性变化自动刷新。</summary>
public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;
    private readonly Action<Exception>? _onError;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null, Action<Exception>? onError = null)
    {
        _execute = execute;
        _canExecute = canExecute;
        _onError = onError;
        CommandRequery.Refreshed += OnRefreshed;
    }

    public RelayCommand(Action execute, Func<bool>? canExecute = null, Action<Exception>? onError = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute(), onError)
    {
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        try
        {
            _execute(parameter);
        }
        catch (Exception ex)
        {
            _onError?.Invoke(ex);
        }
    }

    private void OnRefreshed(object? sender, EventArgs e) => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>异步命令：执行期间自动禁用，避免重复点击；异常交给调用方处理。</summary>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly Func<bool>? _canExecute;
    private readonly Action<Exception>? _onError;
    private bool _isRunning;

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null, Action<Exception>? onError = null)
    {
        _execute = execute;
        _canExecute = canExecute;
        _onError = onError;
        CommandRequery.Refreshed += OnRefreshed;
    }

    public bool IsRunning => _isRunning;

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke() ?? true);

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        _isRunning = true;
        CommandRequery.Refresh();
        try
        {
            await _execute().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _onError?.Invoke(ex);
        }
        finally
        {
            _isRunning = false;
            CommandRequery.Refresh();
        }
    }

    private void OnRefreshed(object? sender, EventArgs e) => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}