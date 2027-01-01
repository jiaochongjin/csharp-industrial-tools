using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NetPortDebug.Core.Models;
using NetPortDebug.Services;
using Tools.Wpf.Common.Logging;

namespace NetPortDebug.ViewModels;

/// <summary>协议调试页 ViewModel 基类：统一连接状态机、参数锁定、日志与帧抓包。</summary>
public abstract partial class ProtocolViewModelBase : ObservableObject, IDisposable
{
    private ConnectionState _state = ConnectionState.Disconnected;
    private string _statusMessage = "未连接";
    private bool _disposed;

    protected ProtocolViewModelBase(string protocolName, IAppLogService log, IFrameLogService frames)
    {
        ProtocolName = protocolName;
        Log = log;
        Frames = frames;
        ConnectCommand = new AsyncRelayCommand(ConnectWrapperAsync, () => CanConnect);
        DisconnectCommand = new AsyncRelayCommand(DisconnectWrapperAsync, () => CanDisconnect);
    }

    protected IAppLogService Log { get; }

    protected IFrameLogService Frames { get; }

    public string ProtocolName { get; }

    public ConnectionState State
    {
        get => _state;
        private set
        {
            if (_state == value)
            {
                return;
            }

            _state = value;
            OnPropertyChanged(nameof(State));
            OnPropertyChanged(nameof(StateText));
            OnPropertyChanged(nameof(StatusLineText));
            OnPropertyChanged(nameof(IsConnected));
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(IsConnecting));
            OnPropertyChanged(nameof(CanEditParameters));
            OnPropertyChanged(nameof(CanConnectNow));
            OnPropertyChanged(nameof(CanDisconnectNow));
            RefreshCommandStates();
        }
    }

    public string StateText => State.ToDisplayText();

    public bool IsConnected => State == ConnectionState.Connected;

    public bool IsBusy => State is ConnectionState.Connecting or ConnectionState.Disconnecting;

    public bool IsConnecting => State == ConnectionState.Connecting;

    /// <summary>连接中、已连接与断开中参数均锁定不可修改。</summary>
    public bool CanEditParameters => State is ConnectionState.Disconnected or ConnectionState.Faulted;

    public bool CanConnectNow => State is ConnectionState.Disconnected or ConnectionState.Faulted;

    public bool CanDisconnectNow => State is ConnectionState.Connected or ConnectionState.Faulted;

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (SetProperty(ref _statusMessage, value))
            {
                OnPropertyChanged(nameof(StatusLineText));
            }
        }
    }

    public string StatusLineText => $"{StateText} · {StatusMessage}";

    public IAsyncRelayCommand ConnectCommand { get; }

    public IAsyncRelayCommand DisconnectCommand { get; }

    protected virtual bool CanConnect => CanConnectNow;

    protected virtual bool CanDisconnect => CanDisconnectNow;

    protected virtual Task ConnectCoreAsync() => Task.CompletedTask;

    protected virtual Task DisconnectCoreAsync() => Task.CompletedTask;

    protected virtual void DisposeCore()
    {
    }

    protected virtual void RefreshCommandStates()
    {
        if (!IsOnUiThread)
        {
            // 后台线程（如 ConfigureAwait(false) 之后的续体）刷新命令可用性时切回 UI 线程，
            // 否则 NotifyCanExecuteChanged 会触发跨线程访问异常。
            RunOnUi(RefreshCommandStates);
            return;
        }

        ConnectCommand.NotifyCanExecuteChanged();
        DisconnectCommand.NotifyCanExecuteChanged();
    }

    /// <summary>当前是否处于 UI 线程（未启动 WPF 消息循环时视为 true）。</summary>
    protected bool IsOnUiThread => Application.Current?.Dispatcher is not { } dispatcher || dispatcher.CheckAccess();

    protected void SetState(ConnectionState state, string message)
    {
        StatusMessage = message;
        State = state;
    }

    protected void UpdateStatusMessage(string message)
    {
        StatusMessage = message;
        OnPropertyChanged(nameof(StatusLineText));
    }

    protected void RunOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(action);
        }
    }

    protected void Info(string message) => Log.Write(AppLogLevel.Info, $"[{ProtocolName}] {message}");

    protected void Warn(string message) => Log.Write(AppLogLevel.Warn, $"[{ProtocolName}] {message}");

    protected void Error(string message) => Log.Write(AppLogLevel.Error, $"[{ProtocolName}] {message}");

    protected void Debug(string message) => Log.Write(AppLogLevel.Debug, $"[{ProtocolName}] {message}");

    private async Task ConnectWrapperAsync()
    {
        if (!CanConnect || State == ConnectionState.Connecting)
        {
            return;
        }

        SetState(ConnectionState.Connecting, "连接中…");
        try
        {
            await ConnectCoreAsync();
            if (State != ConnectionState.Connected)
            {
                SetState(ConnectionState.Connected, "已连接");
            }

            Info($"连接成功（{StatusMessage}）");
        }
        catch (Exception ex)
        {
            string msg = DescribeError(ex);
            SetState(ConnectionState.Faulted, msg);
            Error($"连接失败：{msg}");
            Frames.AddInfo(ProtocolName, string.Empty, "连接失败：" + msg, isError: true);
            try
            {
                await DisconnectCoreAsync();
            }
            catch
            {
                // 清理失败忽略
            }
        }
        finally
        {
            RefreshCommandStates();
        }
    }

    private async Task DisconnectWrapperAsync()
    {
        if (!CanDisconnect || State == ConnectionState.Disconnecting)
        {
            return;
        }

        SetState(ConnectionState.Disconnecting, "断开中…");
        try
        {
            await DisconnectCoreAsync();
            Info("已断开连接");
        }
        catch (Exception ex)
        {
            Warn("断开时出现异常：" + ex.Message);
        }
        finally
        {
            SetState(ConnectionState.Disconnected, "未连接");
            RefreshCommandStates();
        }
    }

    protected static string DescribeError(Exception ex)
    {
        Exception current = ex;
        while (current is AggregateException agg && agg.InnerException is not null)
        {
            current = agg.InnerException;
        }

        while (current.InnerException is not null && current.Message.Contains("See inner exception", StringComparison.OrdinalIgnoreCase))
        {
            current = current.InnerException;
        }

        return string.IsNullOrWhiteSpace(current.Message) ? current.GetType().Name : current.Message;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            DisposeCore();
        }
        catch
        {
            // 退出清理异常忽略
        }

        GC.SuppressFinalize(this);
    }
}
