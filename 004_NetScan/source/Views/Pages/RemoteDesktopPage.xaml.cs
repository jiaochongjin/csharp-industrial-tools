using System.IO;
using System.Reflection;
using System.Windows;
using Microsoft.Win32;
using Renci.SshNet;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NetScan.Infrastructure.Settings;
using NetScan.ViewModels;
using NetScan.Views;
using Tools.Wpf.Common.Logging;
using VncLib;

namespace NetScan.Views.Pages;

/// <summary>远程桌面页：基于 VncLib 的 VNC（RFB）客户端，负责画面合成、鼠标键盘转发与状态日志。</summary>
public partial class RemoteDesktopPage : Page
{

    /// <summary>VncLib 2.0.0 只公开增量刷新；首帧必须发送非增量请求，这里复用其内部请求方法并带公开方法兜底。</summary>
    private static readonly MethodInfo? FramebufferUpdateRequestMethod =
        typeof(RfbClient).GetMethod("SendFramebufferUpdateRequest", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>VncLib 的 SendKey/SendSign 对符号键映射错误且不发送抬起事件；文本输入改为通过其底层 RFB 连接写入正确的 Keysym 键事件。</summary>
    private static readonly FieldInfo? DataStreamField =
        typeof(RfbClient).GetField("_dataStream", BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly MainViewModel _viewModel;
    private readonly IAppSettingsService _settings;
    private readonly Dictionary<Key, uint> _pressedKeys = new();
    private readonly object _sendSync = new();
    private CancellationTokenSource? _refreshLoopCts;
    private bool _isLoadingSettings;
    private bool _hasLoaded;
    private bool _suppressInputSinkText;
    private bool _keyboardNoteLogged;
    private RfbClient? _client;
    private WriteableBitmap? _bitmap;
    private int _connectionGeneration;
    private bool _isConnecting;
    private bool _hasFrame;
    private bool _isFullscreen;
    private bool _sftpBusy;
    private bool _sftpConnecting;
    private SftpClient? _sftpClient;
    private string _sftpSessionKey = string.Empty;
    private string _sftpSessionHost = string.Empty;
    private int _sftpSessionPort;
    private string _sftpSessionUser = string.Empty;
    private double _zoomFactor = 1.0;
    private const double MinZoomFactor = 0.5;
    private const double MaxZoomFactor = 6.0;
    private string _targetHost = string.Empty;
    private int _targetPort = 5900;
    private DateTime _lastMoveSentUtc = DateTime.MinValue;

    public RemoteDesktopPage(MainViewModel viewModel, IAppSettingsService settings)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _settings = settings;
        DataContext = viewModel;
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;

        HostInput.LostFocus += OnSettingsFieldChanged;
        HostInput.TextChanged += OnSettingsFieldChanged;
        PortInput.TextChanged += OnSettingsFieldChanged;
        PortInput.LostFocus += OnSettingsFieldChanged;
        PasswordInput.PasswordChanged += OnSettingsFieldChanged;
        PasswordInput.LostFocus += OnSettingsFieldChanged;
        SftpPortInput.TextChanged += OnSettingsFieldChanged;
        SftpPortInput.LostFocus += OnSettingsFieldChanged;
        SftpUserInput.LostFocus += OnSettingsFieldChanged;
        SftpUserInput.TextChanged += OnSettingsFieldChanged;
        SftpPasswordInput.PasswordChanged += OnSettingsFieldChanged;
        SftpPasswordInput.LostFocus += OnSettingsFieldChanged;
        RemoteDirInput.TextChanged += OnSettingsFieldChanged;
        RemoteDirInput.LostFocus += OnSettingsFieldChanged;
    }

    /// <summary>后台周期性发送增量帧请求：RFB 只在客户端请求后下发刷新，保证远端屏幕持续更新。</summary>
    private void StartRefreshLoop(RfbClient client, int generation)
    {
        StopRefreshLoop();
        var cts = new CancellationTokenSource();
        _refreshLoopCts = cts;
        _ = RunRefreshLoopAsync(client, generation, cts.Token);
    }

    private void StopRefreshLoop()
    {
        CancellationTokenSource? cts = _refreshLoopCts;
        _refreshLoopCts = null;
        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        catch
        {
            // 已释放或已取消
        }

        cts.Dispose();
    }

    private async Task RunRefreshLoopAsync(RfbClient client, int generation, CancellationToken token)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                if (generation != _connectionGeneration || !client.IsConnected)
                {
                    break;
                }

                try
                {
                    // 与键盘 / 鼠标 / 全帧请求共用发送锁，避免后台刷新和界面输入同时写同一个 RFB 流。
                    lock (_sendSync)
                    {
                        if (generation != _connectionGeneration || !client.IsConnected)
                        {
                            break;
                        }

                        client.RefreshScreen();
                    }
                }
                catch
                {
                    // 连接关闭或切换时忽略刷新请求异常，下一轮会检测到已断开并退出。
                }
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
        {
            // 断开连接或切换目标时正常取消
        }
    }

    private bool CanInteract => _client is { IsConnected: true } && _hasFrame && _bitmap is not null;

    /// <summary>远程画面输入框是否持有键盘焦点；主窗口快捷键据此让出 Ctrl+F / Ctrl+数字等远程按键。</summary>
    public bool IsViewerFocused => CanInteract && InputSink.IsKeyboardFocused;

    private void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is Window window)
        {
            window.Closing -= OnHostWindowClosing;
            window.Closing += OnHostWindowClosing;
            window.Deactivated -= OnHostWindowDeactivated;
            window.Deactivated += OnHostWindowDeactivated;
        }
        if (!_isConnecting && !_hasFrame)
        {
            _isLoadingSettings = true;
            try
            {
                AppSettings saved = _settings.Current;
                string host = string.IsNullOrWhiteSpace(_viewModel.RemoteDesktopHost)
                    ? saved.RemoteDesktopHost
                    : _viewModel.RemoteDesktopHost;
                HostInput.Text = string.IsNullOrWhiteSpace(host) ? AppSettings.DefaultRemoteDesktopHost : host.Trim();
                int port = _viewModel.RemoteDesktopHost.Length > 0
                    ? _viewModel.RemoteDesktopPort
                    : saved.RemoteDesktopPort;
                PortInput.Text = (port is > 0 and <= 65535 ? port : AppSettings.DefaultRemoteDesktopPort).ToString();
                PasswordInput.Password = string.IsNullOrEmpty(saved.RemoteDesktopPassword)
                    ? AppSettings.DefaultRemoteDesktopPassword
                    : saved.RemoteDesktopPassword;
                SftpPortInput.Text = (saved.SftpPort is > 0 and <= 65535 ? saved.SftpPort : AppSettings.DefaultSftpPort).ToString();
                string sftpUser = string.IsNullOrWhiteSpace(saved.SftpUsername)
                    ? AppSettings.DefaultSftpUsername
                    : saved.SftpUsername.Trim();
                SftpUserInput.Text = sftpUser;
                SftpPasswordInput.Password = string.IsNullOrEmpty(saved.SftpPassword)
                    ? AppSettings.DefaultSftpPassword
                    : saved.SftpPassword;
                string dir = saved.SftpRemoteDirectory;
                string userName = sftpUser;
                if (string.IsNullOrWhiteSpace(dir))
                {
                    dir = string.IsNullOrWhiteSpace(userName) ? "/home/" : $"/home/{userName}/Downloads";
                }
                else if ((dir == "/" || dir == "/home" || dir == "/home/") && !string.IsNullOrWhiteSpace(userName) && !userName.Equals("root", StringComparison.OrdinalIgnoreCase))
                {
                    // 系统目录对普通账号不可写，自动改到该账号的下载目录。
                    dir = $"/home/{userName}/Downloads";
                }
                RemoteDirInput.Text = dir;
            }
            finally
            {
                _isLoadingSettings = false;
            }

            _hasLoaded = true;
            // 从端口扫描跳转带来的目标，以及自动修正后的远端目录，都写入配置。
            SaveRemoteSettings();
            UpdateSftpIdleState();
            UpdateConnectionInputsEnabled();
            if (!string.IsNullOrWhiteSpace(_viewModel.RemoteDesktopHost))
            {
                _viewModel.RemoteDesktopHost = string.Empty;
            }
        }
    }

    private void OnSettingsFieldChanged(object sender, RoutedEventArgs e)
    {
        if (_isLoadingSettings)
        {
            return;
        }

        SaveRemoteSettings();
        UpdateSftpIdleState();
    }

    /// <summary>SFTP 有独立的连接 / 断开状态，不再跟随 VNC 连接状态；参数变化时自动断开旧会话。</summary>
    private void UpdateSftpIdleState()
    {
        if (_sftpBusy || _sftpConnecting)
        {
            return;
        }

        if (_sftpClient is { IsConnected: true })
        {
            string? currentKey = TryBuildSftpSessionKey();
            if (currentKey is not null && currentKey == _sftpSessionKey)
            {
                ShowSftpConnectedState();
                return;
            }

            // 目标 IP、端口、用户名或密码已修改，旧会话不再对应当前参数，先断开再提示重新连接。
            DisposeSftpClient();
            UpdateSftpActionButtons();
            SetSftpState("未连接", "参数已修改，请重新连接");
            _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info, "SFTP 连接参数已修改，已断开原 SFTP 连接");
            return;
        }

        DisposeSftpClient();
        UpdateSftpActionButtons();
        SetSftpState("未连接", "");
    }

    private static string BuildSftpSessionKey(string host, int port, string user, string password)
        => $"{host}\u001f{port}\u001f{user}\u001f{password}";

    private string? TryBuildSftpSessionKey()
    {
        string host = HostInput.Text.Trim();
        string user = SftpUserInput.Text.Trim();
        string password = SftpPasswordInput.Password;
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(user) || string.IsNullOrEmpty(password))
        {
            return null;
        }

        if (!int.TryParse(SftpPortInput.Text.Trim(), out int port) || port is < 1 or > 65535)
        {
            return null;
        }

        return BuildSftpSessionKey(host, port, user, password);
    }

    private bool IsSftpConnected => _sftpClient is { IsConnected: true };

    private bool IsVncLocked => _isConnecting || _hasFrame || _client is { IsConnected: true };

    private bool IsSftpLocked => _sftpConnecting || _sftpBusy || IsSftpConnected;

    /// <summary>
    /// 连接参数成功后灰显锁定：VNC / SFTP 各自在连接中、已连接期间禁用对应连接参数，手动断开或失败后恢复可编辑；
    /// 共享的目标 IP 在任一连接（VNC 或 SFTP）占用期间锁定。远端目录属于上传运行参数，仅在 SFTP 连接/上传过程中临时禁用。
    /// </summary>
    private void UpdateConnectionInputsEnabled()
    {
        bool vncLocked = IsVncLocked;
        bool sftpLocked = IsSftpLocked;
        HostInput.IsEnabled = !vncLocked && !sftpLocked;
        PortInput.IsEnabled = !vncLocked;
        PasswordInput.IsEnabled = !vncLocked;
        SftpPortInput.IsEnabled = !sftpLocked;
        SftpUserInput.IsEnabled = !sftpLocked;
        SftpPasswordInput.IsEnabled = !sftpLocked;
        RemoteDirInput.IsEnabled = !(_sftpConnecting || _sftpBusy);
    }

    private void UpdateSftpActionButtons()
    {
        bool busy = _sftpBusy || _sftpConnecting;
        bool connected = IsSftpConnected;
        SftpConnectButton.IsEnabled = !busy && !connected;
        SftpDisconnectButton.IsEnabled = !busy && connected;
        SftpUploadButton.IsEnabled = !busy && connected;
        SftpUploadFolderButton.IsEnabled = !busy && connected;
        UpdateConnectionInputsEnabled();
    }

    private void ShowSftpConnectedState()
    {
        SetSftpState("已连接",
            $"SFTP 已连接 {_sftpSessionUser}@{_sftpSessionHost}:{_sftpSessionPort}");
    }

    private void DisposeSftpClient()
    {
        SftpClient? client = _sftpClient;
        _sftpClient = null;
        _sftpSessionKey = string.Empty;
        _sftpSessionHost = string.Empty;
        _sftpSessionPort = 0;
        _sftpSessionUser = string.Empty;
        if (client is not null)
        {
            try { client.Disconnect(); } catch { /* 忽略已关闭连接的异常 */ }
            try { client.Dispose(); } catch { /* 忽略释放异常 */ }
        }
    }

    /// <summary>把远程桌面与 SFTP 页面上已填写的连接参数保存到 config/settings.json。</summary>
    private void SaveRemoteSettings()
    {
        if (_isLoadingSettings || !_hasLoaded)
        {
            return;
        }

        AppSettings saved = _settings.Current;
        saved.RemoteDesktopHost = HostInput.Text.Trim();
        if (int.TryParse(PortInput.Text.Trim(), out int port) && port is > 0 and <= 65535)
        {
            saved.RemoteDesktopPort = port;
        }
        saved.RemoteDesktopPassword = PasswordInput.Password;
        if (int.TryParse(SftpPortInput.Text.Trim(), out int sftpPort) && sftpPort is > 0 and <= 65535)
        {
            saved.SftpPort = sftpPort;
        }
        saved.SftpUsername = SftpUserInput.Text.Trim();
        saved.SftpPassword = SftpPasswordInput.Password;
        saved.SftpRemoteDirectory = RemoteDirInput.Text.Trim();
        _settings.QueueSave();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is Window window)
        {
            window.Closing -= OnHostWindowClosing;
            window.Deactivated -= OnHostWindowDeactivated;
        }

        if (_isFullscreen)
        {
            ExitFullscreen(log: false);
        }

        SaveRemoteSettings();
        ClearInputSink();

        // 切换页面时保留 VNC 连接和后台画面刷新，回到本页即可继续操作；只有点击“断开”或连接失败才关闭连接。
        // 离开页面前释放仍按下的远程按键，避免远端出现粘键。
        ReleaseAllKeys();
    }

    private void OnHostWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        SaveRemoteSettings();
        StopRefreshLoop();
        ReleaseAllKeys();
        DisposeSftpClient();
    }

    private void OnHostWindowDeactivated(object? sender, EventArgs e)
    {
        ClearInputSink();
        ReleaseAllKeys();
    }

    private async void OnConnectClick(object sender, RoutedEventArgs e)
    {
        await ConnectAsync();
    }

    private async Task ConnectAsync()
    {
        string host = HostInput.Text.Trim();
        SaveRemoteSettings();
        if (string.IsNullOrWhiteSpace(host))
        {
            SetInputError("请输入目标 IP 或主机名。");
            return;
        }

        if (!int.TryParse(PortInput.Text.Trim(), out int port) || port is < 1 or > 65535)
        {
            SetInputError("端口必须是 1–65535 的整数");
            return;
        }

        string password = PasswordInput.Password;
        DisconnectCore(string.Empty, log: false);

        int generation = ++_connectionGeneration;
        _targetHost = host;
        _targetPort = port;
        _isConnecting = true;
        _hasFrame = false;
        UpdateConnectionInputsEnabled();

        ConnectButton.IsEnabled = false;
        DisconnectButton.IsEnabled = true;
        CtrlAltDelButton.IsEnabled = false;
        EmptyPanel.Visibility = Visibility.Visible;
        EmptyTitleText.Text = "正在连接…";
        ConnectionStateBadge.Text = "连接中";
        FrameInfoText.Text = "等待画面…";
        StatusText.Text = $"正在连接 {host}:{port} …";
        _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info, $"开始连接 VNC 远程桌面：{host}:{port}");

        try
        {
            RfbClient client = await Task.Run(() =>
            {
                var c = new RfbClient(host, port, password);
                c.ConnectionFailed += (_, args) =>
                    Dispatcher.BeginInvoke(() => OnClientFailed(generation, host, port, args.ShortMessage, args.FullMessage));
                c.ScreenUpdate += (_, args) =>
                {
                    List<RfbRectangle> rects = args.Rects;
                    Dispatcher.BeginInvoke(() => OnScreenUpdate(generation, c, rects));
                };
                c.StartConnection();
                return c;
            });

            if (generation != _connectionGeneration)
            {
                try { client.Disconnect(); } catch { /* 已切换连接或页面已离开 */ }
                return;
            }

            _client = client;
            if (!client.IsConnected)
            {
                OnClientFailed(generation, host, port, "连接失败", "VNC 服务未返回有效连接。");
            }
            else if (generation == _connectionGeneration)
            {
                ConnectionStateBadge.Text = "等待画面";
                StatusText.Text = "正在获取远程画面…";
                UpdateSftpIdleState();
                _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info, $"VNC 身份认证通过：{host}:{port}，正在请求全量首帧");
                RequestFullFrame(client);
            }
        }
        catch (Exception ex)
        {
            if (generation == _connectionGeneration)
            {
                OnClientFailed(generation, host, port, "连接失败", ex.GetBaseException().Message);
            }
        }
        finally
        {
            if (generation == _connectionGeneration)
            {
                _isConnecting = false;
                UpdateConnectionInputsEnabled();
                if (_client is null)
                {
                    // 仅连接失败时恢复“连接”按钮；连接成功后保持灰色禁用。
                    ConnectButton.IsEnabled = true;
                    DisconnectButton.IsEnabled = false;
                }
            }
        }
    }

    /// <summary>请求一帧全量画面。VncLib 的 RefreshScreen 只发增量标志，部分服务端不会返回初始全屏帧。</summary>
    private void RequestFullFrame(RfbClient client)
    {
        try
        {
            ushort width = client.Properties.FramebufferWidth;
            ushort height = client.Properties.FramebufferHeight;
            if (width > 0 && height > 0 && FramebufferUpdateRequestMethod is not null)
            {
                lock (_sendSync)
                {
                    FramebufferUpdateRequestMethod.Invoke(client,
                        new object[] { false, (ushort)0, (ushort)0, width, height });
                }
                return;
            }
        }
        catch
        {
            // 回退到公开刷新接口
        }

        lock (_sendSync)
        {
            client.RefreshScreen();
        }
    }

    private void OnClientFailed(int generation, string host, int port, string shortMessage, string detail)
    {
        if (generation != _connectionGeneration)
        {
            return;
        }

        RfbClient? failed = _client;
        ClearInputSink();
        ReleaseAllKeys(failed);
        _client = null;
        StopRefreshLoop();
        _connectionGeneration++;
        if (_isFullscreen)
        {
            ExitFullscreen(log: false);
        }
        _isConnecting = false;
        _hasFrame = false;
        _bitmap = null;
        ScreenImage.Source = null;
        if (failed is not null)
        {
            try { failed.Disconnect(); } catch { /* 忽略已关闭连接的异常 */ }
        }

        string message = string.IsNullOrWhiteSpace(detail) ? shortMessage : $"{shortMessage}：{detail}";
        EmptyPanel.Visibility = Visibility.Visible;
        EmptyTitleText.Text = "连接失败";
        ConnectionStateBadge.Text = "连接失败";
        FrameInfoText.Text = "未连接";
        StatusText.Text = message;
        ConnectButton.IsEnabled = true;
        DisconnectButton.IsEnabled = false;
        CtrlAltDelButton.IsEnabled = false;
        UpdateConnectionInputsEnabled();
        UpdateSftpIdleState();
        _viewModel.ReportRemoteDesktopLog(AppLogLevel.Warn, $"VNC 连接失败（{host}:{port}）：{message}");
    }

    private void OnScreenUpdate(int generation, RfbClient client, List<RfbRectangle> rects)
    {
        if (generation != _connectionGeneration)
        {
            return;
        }

        // 首帧可能在 StartConnection 返回前到达，先接纳当前连接对象。
        if (_client is null)
        {
            _client = client;
        }
        else if (!ReferenceEquals(client, _client))
        {
            return;
        }

        if (rects.Count == 0)
        {
            return;
        }

        try
        {
            if (_bitmap is null)
            {
                int width = client.Properties.FramebufferWidth;
                int height = client.Properties.FramebufferHeight;
                if (width <= 0 || height <= 0)
                {
                    width = rects.Max(r => r.PosX + r.Width);
                    height = rects.Max(r => r.PosY + r.Height);
                }

                if (width <= 0 || height <= 0)
                {
                    return;
                }

                _bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgr32, null);
                ScreenImage.Source = _bitmap;
            }

            foreach (RfbRectangle rect in rects)
            {
                if (rect.PixelData is null || rect.Width == 0 || rect.Height == 0)
                {
                    continue;
                }

                _bitmap.WritePixels(new Int32Rect(rect.PosX, rect.PosY, rect.Width, rect.Height),
                    rect.PixelData, rect.Width * 4, 0);
            }

            bool isFirstFrame = !_hasFrame;
            if (isFirstFrame)
            {
                _hasFrame = true;
                _zoomFactor = 1.0;
                StartRefreshLoop(client, generation);
                _isConnecting = false;
                UpdateConnectionInputsEnabled();
                UpdateZoomLabels();
                UpdateViewerZoomLayout();
                Dispatcher.BeginInvoke(UpdateViewerZoomLayout, DispatcherPriority.Loaded);
                EmptyPanel.Visibility = Visibility.Collapsed;
                ConnectionStateBadge.Text = "已连接";
                FrameInfoText.Text = $"已连接 · {_bitmap.PixelWidth}×{_bitmap.PixelHeight}";
                StatusText.Text = $"已连接 {_targetHost}:{_targetPort}";
                ConnectButton.IsEnabled = false;
                DisconnectButton.IsEnabled = true;
                CtrlAltDelButton.IsEnabled = true;
                _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info,
                    $"VNC 远程桌面已连接：{_targetHost}:{_targetPort}，分辨率 {_bitmap.PixelWidth}×{_bitmap.PixelHeight}");
                FocusViewerInput();
                Dispatcher.BeginInvoke(FocusViewerInput, DispatcherPriority.Input);
            }
        }
        catch (Exception ex)
        {
            _viewModel.ReportRemoteDesktopLog(AppLogLevel.Warn, $"VNC 画面处理失败：{ex.Message}");
        }
    }

    // ===== 缩放与全屏 =====

    private void OnViewerSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateViewerZoomLayout();
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) => SetZoomFactor(_zoomFactor * 1.25);

    private void OnZoomOutClick(object sender, RoutedEventArgs e) => SetZoomFactor(_zoomFactor / 1.25);

    private void OnZoomFitClick(object sender, RoutedEventArgs e) => SetZoomFactor(1.0);

    private void OnFullscreenClick(object sender, RoutedEventArgs e)
    {
        if (_isFullscreen)
        {
            ExitFullscreen(log: true);
        }
        else
        {
            EnterFullscreen();
        }
    }

    private void OnExitFullscreenClick(object sender, RoutedEventArgs e) => ExitFullscreen(log: true);

    private void SetZoomFactor(double factor)
    {
        if (_bitmap is null)
        {
            return;
        }

        // 记录缩放前视口中心在画面中的比例，缩放后保持同一观察位置。
        double centerX = ViewerScroll.ScrollableWidth > 0
            ? (ViewerScroll.HorizontalOffset + ViewerScroll.ViewportWidth / 2.0) / ViewerScroll.ExtentWidth
            : 0.5;
        double centerY = ViewerScroll.ScrollableHeight > 0
            ? (ViewerScroll.VerticalOffset + ViewerScroll.ViewportHeight / 2.0) / ViewerScroll.ExtentHeight
            : 0.5;

        _zoomFactor = Math.Clamp(factor, MinZoomFactor, MaxZoomFactor);
        UpdateZoomLabels();
        UpdateViewerZoomLayout();
        Dispatcher.BeginInvoke(() =>
        {
            if (ViewerScroll.ScrollableWidth > 0)
            {
                ViewerScroll.ScrollToHorizontalOffset(centerX * ViewerScroll.ExtentWidth - ViewerScroll.ViewportWidth / 2.0);
            }
            if (ViewerScroll.ScrollableHeight > 0)
            {
                ViewerScroll.ScrollToVerticalOffset(centerY * ViewerScroll.ExtentHeight - ViewerScroll.ViewportHeight / 2.0);
            }
        }, DispatcherPriority.Loaded);
    }

    private void UpdateZoomLabels()
    {
        string text = $"{Math.Round(_zoomFactor * 100)}%";
        ZoomText.Text = text;
        FullscreenZoomText.Text = text;
    }

    private void UpdateViewerZoomLayout()
    {
        if (_bitmap is null)
        {
            return;
        }

        double viewWidth = ViewerScroll.ActualWidth;
        double viewHeight = ViewerScroll.ActualHeight;
        if (viewWidth <= 10 || viewHeight <= 10)
        {
            return;
        }

        double fitScale = Math.Min(viewWidth / _bitmap.PixelWidth, viewHeight / _bitmap.PixelHeight);
        double scale = fitScale * _zoomFactor;
        double displayWidth = Math.Max(1, _bitmap.PixelWidth * scale);
        double displayHeight = Math.Max(1, _bitmap.PixelHeight * scale);
        bool overflow = displayWidth > viewWidth + 0.5 || displayHeight > viewHeight + 0.5;

        ViewerSurface.Width = displayWidth;
        ViewerSurface.Height = displayHeight;
        ViewerScroll.HorizontalScrollBarVisibility = overflow ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        ViewerScroll.VerticalScrollBarVisibility = overflow ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        ViewerScroll.HorizontalContentAlignment = overflow ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        ViewerScroll.VerticalContentAlignment = overflow ? VerticalAlignment.Top : VerticalAlignment.Center;
    }

    private void EnterFullscreen()
    {
        if (_isFullscreen || !_hasFrame)
        {
            return;
        }

        _isFullscreen = true;
        if (Window.GetWindow(this) is MainWindow mainWindow)
        {
            mainWindow.SetRemoteFullscreen(true);
        }

        PageHeaderPanel.Visibility = Visibility.Collapsed;
        ConnectionCard.Visibility = Visibility.Collapsed;
        ViewerHeader.Visibility = Visibility.Collapsed;
        RootGrid.Margin = new Thickness(0);
        ViewerCard.Margin = new Thickness(0);
        ViewerCard.Padding = new Thickness(0);
        ViewerCard.CornerRadius = new CornerRadius(0);
        ViewerCard.BorderThickness = new Thickness(0);
        ViewerCard.Effect = null;
        ViewerFrame.CornerRadius = new CornerRadius(0);
        FullscreenOverlay.Visibility = Visibility.Visible;

        _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info, "进入远程桌面全屏模式（F11 或 Esc 退出）");
        Dispatcher.BeginInvoke(() =>
        {
            UpdateViewerZoomLayout();
            FocusViewerInput();
        }, DispatcherPriority.Loaded);
    }

    private void ExitFullscreen(bool log)
    {
        if (!_isFullscreen)
        {
            return;
        }

        _isFullscreen = false;
        if (Window.GetWindow(this) is MainWindow mainWindow)
        {
            mainWindow.SetRemoteFullscreen(false);
        }

        PageHeaderPanel.Visibility = Visibility.Visible;
        ConnectionCard.Visibility = Visibility.Visible;
        ViewerHeader.Visibility = Visibility.Visible;
        RootGrid.Margin = new Thickness(28, 18, 28, 26);
        ViewerCard.Margin = new Thickness(0, 16, 0, 0);
        ViewerCard.Padding = new Thickness(24);
        ViewerCard.CornerRadius = new CornerRadius(28);
        ViewerCard.BorderThickness = new Thickness(1);
        ViewerCard.ClearValue(EffectProperty);
        ViewerFrame.CornerRadius = new CornerRadius(18);
        FullscreenOverlay.Visibility = Visibility.Collapsed;

        if (log)
        {
            _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info, "退出远程桌面全屏模式");
        }

        Dispatcher.BeginInvoke(() =>
        {
            UpdateViewerZoomLayout();
            FocusViewerInput();
        }, DispatcherPriority.Loaded);
    }

    // ===== 文件传输（SFTP） =====

    private async void OnSftpConnectClick(object sender, RoutedEventArgs e)
    {
        await ConnectSftpAsync();
    }

    private async Task ConnectSftpAsync()
    {
        if (_sftpBusy || _sftpConnecting || IsSftpConnected)
        {
            return;
        }

        if (!TryPrepareSftpInputs(out string host, out int sftpPort, out string user, out string password, out string remoteDir))
        {
            return;
        }

        DisposeSftpClient();
        string sessionKey = BuildSftpSessionKey(host, sftpPort, user, password);
        _sftpConnecting = true;
        UpdateSftpActionButtons();
        SftpProgress.Visibility = Visibility.Visible;
        SftpProgress.IsIndeterminate = true;
        SftpProgress.Value = 0;
        SetSftpState("连接中", $"正在连接 SFTP {user}@{host}:{sftpPort} …");
        _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info, $"开始连接 SFTP：{user}@{host}:{sftpPort}，目录 {remoteDir}");

        SftpClient? client = null;
        try
        {
            (client, string resolvedDir) = await Task.Run(() =>
            {
                var c = new SftpClient(host, sftpPort, user, password);
                try
                {
                    c.Connect();
                    string rd = ResolveRemoteDirectory(c, remoteDir);
                    if (!c.Exists(rd))
                    {
                        throw new DirectoryNotFoundException($"远端目录不存在：{rd}");
                    }
                    return (c, rd);
                }
                catch
                {
                    try { c.Disconnect(); } catch { /* 忽略已关闭连接的异常 */ }
                    try { c.Dispose(); } catch { /* 忽略释放异常 */ }
                    throw;
                }
            });

            if (_sftpConnecting && TryBuildSftpSessionKey() == sessionKey)
            {
                _sftpClient = client;
                client = null;
                _sftpSessionKey = sessionKey;
                _sftpSessionHost = host;
                _sftpSessionPort = sftpPort;
                _sftpSessionUser = user;
                SftpProgress.Visibility = Visibility.Collapsed;
                ShowSftpConnectedState();
                _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info,
                    $"SFTP 已连接：{user}@{host}:{sftpPort}，默认上传目录 {resolvedDir}");
            }
            else
            {
                DisposeSftpClient();
                SetSftpState("未连接", "参数已修改，请重新连接");
            }
        }
        catch (Exception ex)
        {
            string message = FormatSftpError(ex, remoteDir, user);
            SetSftpState("连接失败", $"连接失败：{message}");
            _viewModel.ReportRemoteDesktopLog(AppLogLevel.Warn,
                $"SFTP 连接失败（{user}@{host}:{sftpPort}）：{message}");
        }
        finally
        {
            if (client is not null)
            {
                try { client.Disconnect(); } catch { /* 忽略已关闭连接的异常 */ }
                try { client.Dispose(); } catch { /* 忽略释放异常 */ }
            }

            _sftpConnecting = false;
            SftpProgress.IsIndeterminate = false;
            if (!IsSftpConnected)
            {
                SftpProgress.Visibility = Visibility.Collapsed;
            }
            UpdateSftpActionButtons();
        }
    }

    private void OnSftpDisconnectClick(object sender, RoutedEventArgs e)
    {
        if (_sftpBusy || _sftpConnecting || _sftpClient is null)
        {
            return;
        }

        DisposeSftpClient();
        SftpProgress.Visibility = Visibility.Collapsed;
        SftpProgress.IsIndeterminate = false;
        UpdateSftpActionButtons();
        SetSftpState("未连接", "");
        _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info, "已断开 SFTP 连接");
    }

    private static string FormatSftpError(Exception ex, string remoteDir, string user)
    {
        string message = ex.GetBaseException().Message;
        if (message.Contains("permission denied", StringComparison.OrdinalIgnoreCase))
        {
            message += "（远端目录无写入权限）";
        }
        return message;
    }

    private async void OnSftpUploadClick(object sender, RoutedEventArgs e)
    {
        if (_sftpBusy || _sftpConnecting || !IsSftpConnected)
        {
            if (!_sftpBusy && !_sftpConnecting)
            {
                SetSftpState("未连接", "请先连接 SFTP");
            }
            return;
        }

        if (!TryPrepareSftpInputs(out string host, out int sftpPort, out string user, out string password, out string remoteDir))
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = "选择要传输到远程桌面的文件",
            Multiselect = true,
            CheckFileExists = true
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        string[] files = dialog.FileNames;
        if (files.Length == 0)
        {
            return;
        }

        var entries = files.Select(f => (f, Path.GetFileName(f))).ToList();
        await RunSftpTransferAsync(host, sftpPort, user, remoteDir,
            $"开始上传 {files.Length} 个文件到远端：{user}@{host}:{sftpPort}，目录 {remoteDir}",
            (client, resolvedDir, report) =>
            {
                UploadFilesWithProgress(client, resolvedDir, entries, report);
                return $"已上传 {files.Length} 个文件到 {resolvedDir}";
            });
    }

    private async void OnSftpUploadFolderClick(object sender, RoutedEventArgs e)
    {
        if (_sftpBusy || _sftpConnecting || !IsSftpConnected)
        {
            if (!_sftpBusy && !_sftpConnecting)
            {
                SetSftpState("未连接", "请先连接 SFTP");
            }
            return;
        }

        if (!TryPrepareSftpInputs(out string host, out int sftpPort, out string user, out string password, out string remoteDir))
        {
            return;
        }

        var dialog = new OpenFolderDialog
        {
            Title = "选择要上传到远程桌面的文件夹",
            Multiselect = false
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true)
        {
            return;
        }

        string folder = dialog.FolderName.TrimEnd('\\', '/');
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }

        string folderName = Path.GetFileName(folder);
        if (string.IsNullOrWhiteSpace(folderName))
        {
            folderName = "upload";
        }

        List<(string LocalPath, string RelativePath)> entries;
        try
        {
            entries = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Select(f => (f, Path.GetRelativePath(folder, f).Replace('\\', '/')))
                .ToList();
        }
        catch (Exception ex)
        {
            SetSftpState("上传失败", $"读取本地文件夹失败：{ex.GetBaseException().Message}");
            return;
        }

        if (entries.Count == 0)
        {
            SetSftpState("已连接", $"文件夹 {folderName} 为空，没有可上传的文件。");
            return;
        }

        await RunSftpTransferAsync(host, sftpPort, user, remoteDir,
            $"开始上传文件夹 {folderName}（{entries.Count} 个文件）到远端：{user}@{host}:{sftpPort}，目录 {remoteDir}",
            (client, resolvedDir, report) =>
            {
                string targetRoot = resolvedDir.TrimEnd('/') + "/" + folderName;
                EnsureRemoteDirectory(client, targetRoot);
                UploadFilesWithProgress(client, targetRoot, entries, report);
                return $"已上传 {folderName}：{entries.Count} 个文件";
            });
    }

    private bool TryPrepareSftpInputs(out string host, out int sftpPort, out string user, out string password, out string remoteDir)
    {
        host = HostInput.Text.Trim();
        user = SftpUserInput.Text.Trim();
        password = SftpPasswordInput.Password;
        remoteDir = RemoteDirInput.Text.Trim();
        sftpPort = 0;
        SaveRemoteSettings();
        if (!int.TryParse(SftpPortInput.Text.Trim(), out sftpPort) || sftpPort is < 1 or > 65535)
        {
            SetSftpState("参数错误", "SSH 端口必须是 1–65535 的整数");
            return false;
        }
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(user) || string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(remoteDir))
        {
            SetSftpState("参数错误", "请填写完整 SFTP 参数");
            return false;
        }
        if ((remoteDir == "/" || remoteDir == "/home" || remoteDir == "/home/")
            && !user.Equals("root", StringComparison.OrdinalIgnoreCase))
        {
            SetSftpState("参数错误", "远端目录不可写，请改用 /home/{user}/Downloads 或 ~/Downloads".Replace("{user}", user));
            return false;
        }
        return true;
    }

    /// <summary>统一更新 SFTP 状态胶囊与状态文字颜色（连接中黄 / 成功绿 / 失败红 / 未连接灰）。</summary>
    private void SetSftpState(string state, string text)
    {
        SftpStateBadge.Text = state;
        SftpStatusText.Tag = state;
        SftpStatusText.Text = text;
    }

    private async Task RunSftpTransferAsync(
        string host,
        int sftpPort,
        string user,
        string remoteDir,
        string startLog,
        Func<SftpClient, string, Action<string, int?>, string> transfer)
    {
        SftpClient? session = _sftpClient;
        if (session is null || !session.IsConnected)
        {
            DisposeSftpClient();
            UpdateSftpActionButtons();
            SetSftpState("未连接", "SFTP 已断开，请重新连接");
            return;
        }

        _sftpBusy = true;
        UpdateSftpActionButtons();
        SftpProgress.Visibility = Visibility.Visible;
        SftpProgress.IsIndeterminate = true;
        SftpProgress.Value = 0;
        SetSftpState("上传中", $"正在准备上传到 {user}@{host}:{sftpPort} …");
        _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info, startLog);

        try
        {
            string completion = await Task.Run(() =>
            {
                string resolvedDir = ResolveRemoteDirectory(session, remoteDir);
                if (!session.Exists(resolvedDir))
                {
                    throw new DirectoryNotFoundException($"远端目录不存在：{resolvedDir}");
                }

                void Report(string text, int? percent)
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (percent is not null)
                        {
                            SftpProgress.IsIndeterminate = false;
                            SftpProgress.Value = percent.Value;
                        }
                        if (!string.IsNullOrEmpty(text))
                        {
                            SetSftpState("上传中", text);
                        }
                    });
                }

                return transfer(session, resolvedDir, Report);
            });

            SftpProgress.IsIndeterminate = false;
            SftpProgress.Value = 100;
            SetSftpState("已连接", completion);
            _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info, completion);
        }
        catch (Exception ex)
        {
            string message = FormatSftpError(ex, remoteDir, user);
            bool stillConnected = false;
            try { stillConnected = session.IsConnected; } catch { /* 连接对象可能已释放 */ }
            if (!stillConnected)
            {
                if (ReferenceEquals(_sftpClient, session))
                {
                    DisposeSftpClient();
                }
                message += "（连接已断开）";
            }

            SetSftpState("上传失败", $"上传失败：{message}");
            _viewModel.ReportRemoteDesktopLog(AppLogLevel.Warn,
                $"SFTP 上传失败（{user}@{host}:{sftpPort}）：{message}");
        }
        finally
        {
            _sftpBusy = false;
            SftpProgress.IsIndeterminate = false;
            UpdateSftpActionButtons();
        }
    }

    private static string ResolveRemoteDirectory(SftpClient client, string remoteDir)
    {
        if (remoteDir == "~" || remoteDir.StartsWith("~/", StringComparison.Ordinal))
        {
            return client.WorkingDirectory.TrimEnd('/') + remoteDir[1..];
        }
        return remoteDir;
    }

    private static void EnsureRemoteDirectory(SftpClient client, string directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || directory == "/")
        {
            return;
        }

        string normalized = directory.Replace('\\', '/');
        string current = normalized.StartsWith('/') ? string.Empty : ".";
        foreach (string segment in normalized.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            current += "/" + segment;
            if (!client.Exists(current))
            {
                client.CreateDirectory(current);
            }
        }
    }

    private static void UploadFilesWithProgress(
        SftpClient client,
        string baseDir,
        IReadOnlyList<(string LocalPath, string RelativePath)> entries,
        Action<string, int?> report)
    {
        long totalBytes = 0;
        foreach (var entry in entries)
        {
            totalBytes += new FileInfo(entry.LocalPath).Length;
        }

        long completedBytes = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            (string localPath, string relativePath) = entries[i];
            string relative = relativePath.Replace('\\', '/').TrimStart('/');
            string remotePath = baseDir.TrimEnd('/') + "/" + relative;
            int slash = remotePath.LastIndexOf('/');
            if (slash > 0)
            {
                EnsureRemoteDirectory(client, remotePath[..slash]);
            }

            long fileSize = new FileInfo(localPath).Length;
            long baseBytes = completedBytes;
            int startPercent = totalBytes > 0 ? (int)Math.Clamp(baseBytes * 100 / totalBytes, 0, 100) : 100;
            report($"正在上传 {i + 1}/{entries.Count}：{relative}", startPercent);
            int lastPercent = startPercent;
            using FileStream input = File.OpenRead(localPath);
            client.UploadFile(input, remotePath, true, uploaded =>
            {
                int percent = totalBytes > 0
                    ? (int)Math.Clamp((baseBytes + (long)uploaded) * 100 / totalBytes, 0, 100)
                    : 100;
                if (percent != lastPercent)
                {
                    lastPercent = percent;
                    report(string.Empty, percent);
                }
            });
            completedBytes += fileSize;
        }
    }

    private void OnDisconnectClick(object sender, RoutedEventArgs e)
    {
        if (_client is null && !_isConnecting)
        {
            return;
        }

        DisconnectCore("已断开远程桌面连接。", log: true);
    }

    private void DisconnectCore(string status, bool log)
    {
        _connectionGeneration++;
        StopRefreshLoop();
        if (_isFullscreen)
        {
            ExitFullscreen(log: false);
        }

        _isConnecting = false;
        _hasFrame = false;
        ClearInputSink();
        ReleaseAllKeys();

        RfbClient? client = _client;
        _client = null;
        if (client is not null)
        {
            try { client.Disconnect(); } catch { /* 忽略已关闭连接的异常 */ }
        }

        _bitmap = null;
        _zoomFactor = 1.0;
        UpdateZoomLabels();
        ViewerSurface.Width = double.NaN;
        ViewerSurface.Height = double.NaN;
        ScreenImage.Source = null;
        EmptyPanel.Visibility = Visibility.Visible;
        EmptyTitleText.Text = "尚未连接远程桌面";
        ConnectionStateBadge.Text = "未连接";
        FrameInfoText.Text = "未连接";
        if (!string.IsNullOrWhiteSpace(status))
        {
            StatusText.Text = status;
        }

        ConnectButton.IsEnabled = true;
        DisconnectButton.IsEnabled = false;
        CtrlAltDelButton.IsEnabled = false;
        UpdateConnectionInputsEnabled();
        UpdateSftpIdleState();

        if (log)
        {
            _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info, status);
        }
    }

    private void SetInputError(string message)
    {
        StatusText.Text = message;
        ConnectionStateBadge.Text = "参数错误";
        _viewModel.ReportRemoteDesktopLog(AppLogLevel.Warn, "VNC 连接参数错误：" + message);
    }

    private void OnCtrlAltDelClick(object sender, RoutedEventArgs e)
    {
        if (_client is not { IsConnected: true } client)
        {
            return;
        }

        try
        {
            lock (_sendSync)
            {
                client.SendKeyCombination(KeyCombination.CtrlAltDel);
            }
            _viewModel.ReportRemoteDesktopLog(AppLogLevel.Info, "已向远程桌面发送 Ctrl+Alt+Del");
        }
        catch (Exception ex)
        {
            _viewModel.ReportRemoteDesktopLog(AppLogLevel.Warn, $"发送 Ctrl+Alt+Del 失败：{ex.Message}");
        }
    }

    // ===== 鼠标输入 =====

    private void OnViewerMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!CanInteract)
        {
            return;
        }

        FocusViewerInput();
        ViewerSurface.CaptureMouse();
        byte mask = (byte)(GetButtonMask(e) | GetButtonBit(e.ChangedButton));
        SendPointer(e.GetPosition(ViewerSurface), mask);
        e.Handled = true;
    }

    private void OnViewerMouseMove(object sender, MouseEventArgs e)
    {
        if (!CanInteract)
        {
            return;
        }

        byte mask = GetButtonMask(e);
        if (mask == 0)
        {
            DateTime now = DateTime.UtcNow;
            if ((now - _lastMoveSentUtc).TotalMilliseconds < 15)
            {
                return;
            }
            _lastMoveSentUtc = now;
        }

        SendPointer(e.GetPosition(ViewerSurface), mask);
    }

    private void OnViewerMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!CanInteract)
        {
            return;
        }

        // 松开时明确清除 ChangedButton 对应的位，避免 WPF 在 MouseUp 时仍报告按键按下。
        byte mask = (byte)(GetButtonMask(e) & ~GetButtonBit(e.ChangedButton));
        SendPointer(e.GetPosition(ViewerSurface), mask);
        if (mask == 0)
        {
            ViewerSurface.ReleaseMouseCapture();
        }
        e.Handled = true;
    }

    private static byte GetButtonBit(MouseButton button) => button switch
    {
        MouseButton.Left => 1,
        MouseButton.Middle => 2,
        MouseButton.Right => 4,
        _ => 0
    };

    private void OnViewerMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!CanInteract)
        {
            return;
        }

        byte wheelMask = e.Delta > 0 ? (byte)8 : (byte)16;
        SendPointer(e.GetPosition(ViewerSurface), wheelMask);
        e.Handled = true;
    }

    /// <summary>丢失鼠标捕获时释放所有按键，防止远端残留按下状态。</summary>
    private void OnViewerLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (!CanInteract)
        {
            return;
        }

        SendPointer(e.GetPosition(ViewerSurface), 0);
    }

    private static byte GetButtonMask(MouseEventArgs e)
    {
        byte mask = 0;
        if (e.LeftButton == MouseButtonState.Pressed) mask |= 1;
        if (e.MiddleButton == MouseButtonState.Pressed) mask |= 2;
        if (e.RightButton == MouseButtonState.Pressed) mask |= 4;
        return mask;
    }

    private void SendPointer(Point position, byte buttonMask)
    {
        if (_client is not { IsConnected: true } client || _bitmap is null)
        {
            return;
        }

        if (!TryMapToFramebuffer(position, _bitmap.PixelWidth, _bitmap.PixelHeight, out ushort x, out ushort y))
        {
            return;
        }

        try
        {
            lock (_sendSync)
            {
                client.SendMouseClick(x, y, buttonMask);
            }
        }
        catch (Exception ex)
        {
            _viewModel.ReportRemoteDesktopLog(AppLogLevel.Warn, $"发送鼠标事件失败：{ex.Message}");
        }
    }

    /// <summary>把画面控件坐标映射到远程 framebuffer 坐标（ViewerSurface 与缩放后的画面等大）。</summary>
    private bool TryMapToFramebuffer(Point position, int frameWidth, int frameHeight, out ushort x, out ushort y)
    {
        x = 0;
        y = 0;
        double viewWidth = ViewerSurface.ActualWidth;
        double viewHeight = ViewerSurface.ActualHeight;
        if (viewWidth <= 0 || viewHeight <= 0 || frameWidth <= 0 || frameHeight <= 0)
        {
            return false;
        }

        double nx = position.X / viewWidth * frameWidth;
        double ny = position.Y / viewHeight * frameHeight;
        if (nx < 0 || ny < 0 || nx >= frameWidth || ny >= frameHeight)
        {
            return false;
        }

        x = (ushort)Math.Clamp((int)nx, 0, frameWidth - 1);
        y = (ushort)Math.Clamp((int)ny, 0, frameHeight - 1);
        return true;
    }

    // ===== 键盘输入 =====

    private void FocusViewerInput()
    {
        if (!CanInteract)
        {
            return;
        }

        InputSink.Focus();
        Keyboard.Focus(InputSink);
    }

    private void ClearInputSink()
    {
        if (_suppressInputSinkText || InputSink.Text.Length == 0)
        {
            return;
        }

        _suppressInputSinkText = true;
        try
        {
            InputSink.Clear();
        }
        finally
        {
            _suppressInputSinkText = false;
        }
    }

    /// <summary>透明输入框收到的文本（含大小写、符号和输入法提交字符）逐字按 Keysym 发送给远端。</summary>
    private void OnInputSinkTextChanged(object sender, TextChangedEventArgs e)
    {
        string text = InputSink.Text;
        if (_suppressInputSinkText || text.Length == 0)
        {
            if (text.Length > 0)
            {
                ClearInputSink();
            }
            return;
        }

        ClearInputSink();
        if (!CanInteract)
        {
            return;
        }

        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            uint keysym;
            if (char.IsHighSurrogate(ch) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                keysym = 0x01000000u | (uint)char.ConvertToUtf32(ch, text[i + 1]);
                i++;
            }
            else if (ch == '\r' || ch == '\n')
            {
                keysym = 0xFF0D;
            }
            else if (ch == '\t')
            {
                keysym = 0xFF09;
            }
            else if (ch is >= ' ' and <= '~')
            {
                keysym = ch;
            }
            else if (ch < ' ')
            {
                continue;
            }
            else
            {
                keysym = 0x01000000u | ch;
            }

            SendKeysym(keysym, true);
            SendKeysym(keysym, false);
        }
    }

    private void OnViewerLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is DependencyObject next && (ReferenceEquals(next, InputSink) || InputSink.IsAncestorOf(next)))
        {
            return;
        }

        ReleaseAllKeys();
    }

    private void OnViewerKeyDown(object sender, KeyEventArgs e)
    {
        Key key = e.Key;
        bool isImeCompositionKey = false;
        if (key == Key.System)
        {
            key = e.SystemKey;
        }
        else if (key == Key.ImeProcessed)
        {
            key = e.ImeProcessedKey;
            isImeCompositionKey = true;
        }
        else if (key == Key.DeadCharProcessed)
        {
            key = e.DeadCharProcessedKey;
            isImeCompositionKey = true;
        }
        else if (key == Key.None)
        {
            return;
        }

        bool hasControlOrAlt = (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0;
        if (key == Key.F11 && !hasControlOrAlt)
        {
            if (_isFullscreen)
            {
                ExitFullscreen(log: true);
            }
            else
            {
                EnterFullscreen();
            }
            e.Handled = true;
            return;
        }

        if (_isFullscreen && key == Key.Escape && !hasControlOrAlt)
        {
            ExitFullscreen(log: true);
            e.Handled = true;
            return;
        }

        if (!CanInteract)
        {
            return;
        }

        // 符号键直接发送 ASCII Keysym（含中文输入法 ImeProcessed 状态），避免中文输入法把 , . 等转成全角字符或映射异常。
        if (!hasControlOrAlt && IsDirectAsciiSymbolKey(key))
        {
            e.Handled = true;
            if (!e.IsRepeat && TryGetKeysym(key, Keyboard.Modifiers, out uint symbolKeysym))
            {
                SendKeysym(symbolKeysym, true);
                SendKeysym(symbolKeysym, false);
            }
            return;
        }

        if (isImeCompositionKey)
        {
            // 输入法组字中的字母、数字、空格等按键交给透明输入框与 IME 处理。
            return;
        }

        // 普通字符键（字母、数字、空格）交给透明输入框生成真实字符，避免 VncLib 的 SendKey 对符号和 Shift 映射错误。
        if (!hasControlOrAlt && IsTextInputKey(key))
        {
            return;
        }

        if (!TryGetKeysym(key, Keyboard.Modifiers, out uint keysym))
        {
            return;
        }

        // 吃掉所有已映射按键（含 Tab / 方向键 / 退格），防止焦点被 WPF 导航抢走；长按重复由远端系统处理。
        e.Handled = true;
        if (e.IsRepeat)
        {
            return;
        }

        if (!_pressedKeys.ContainsKey(key))
        {
            _pressedKeys[key] = keysym;
            SendKeysym(keysym, true);
        }
    }

    private void OnViewerKeyUp(object sender, KeyEventArgs e)
    {
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_pressedKeys.Remove(key, out uint keysym))
        {
            SendKeysym(keysym, false);
            e.Handled = true;
        }
    }

    private void ReleaseAllKeys(RfbClient? client = null)
    {
        if (_pressedKeys.Count == 0)
        {
            return;
        }

        RfbClient? target = client ?? _client;
        foreach (uint keysym in _pressedKeys.Values)
        {
            SendKeysym(keysym, false, target);
        }
        _pressedKeys.Clear();
    }

    /// <summary>按 RFB ClientKeyEvent 直接写入 X11 Keysym 的按下/抬起事件，支持全部可打印字符与抬起释放。</summary>
    private void SendKeysym(uint keysym, bool isDown, RfbClient? client = null)
    {
        client ??= _client;
        if (client is not { IsConnected: true })
        {
            return;
        }

        try
        {
            if (DataStreamField?.GetValue(client) is not Stream stream)
            {
                if (!_keyboardNoteLogged)
                {
                    _keyboardNoteLogged = true;
                    _viewModel.ReportRemoteDesktopLog(AppLogLevel.Warn, "远程键盘初始化失败：VNC 发送流不可用。");
                }
                return;
            }

            byte[] message = new byte[8];
            message[0] = 4; // RFB ClientKeyEvent
            message[1] = (byte)(isDown ? 1 : 0);
            message[4] = (byte)(keysym >> 24);
            message[5] = (byte)(keysym >> 16);
            message[6] = (byte)(keysym >> 8);
            message[7] = (byte)keysym;

            lock (_sendSync)
            {
                stream.Write(message, 0, message.Length);
                stream.Flush();
            }
        }
        catch (Exception ex)
        {
            _viewModel.ReportRemoteDesktopLog(AppLogLevel.Warn, $"发送键盘事件失败：{ex.Message}");
        }
    }

    private static bool IsTextInputKey(Key key)
    {
        int code = (int)key;
        return (code >= (int)Key.A && code <= (int)Key.Z)
            || (code >= (int)Key.D0 && code <= (int)Key.D9)
            || key == Key.Space
            || IsDirectAsciiSymbolKey(key);
    }

    private static bool IsDirectAsciiSymbolKey(Key key)
    {
        return key is Key.OemSemicolon or Key.OemPlus or Key.OemComma or Key.OemMinus or Key.OemPeriod
            or Key.OemQuestion or Key.OemTilde or Key.OemOpenBrackets or Key.OemPipe
            or Key.OemCloseBrackets or Key.OemQuotes or Key.OemBackslash;
    }

    private static bool TryGetKeysym(Key key, ModifierKeys modifiers, out uint keysym)
    {
        bool shift = (modifiers & ModifierKeys.Shift) != 0;
        int code = (int)key;
        if (code >= (int)Key.A && code <= (int)Key.Z)
        {
            keysym = (uint)('a' + (code - (int)Key.A));
            if (shift) keysym -= 32;
            return true;
        }

        if (code >= (int)Key.D0 && code <= (int)Key.D9)
        {
            const string shiftedDigits = ")!@#$%^&*(";
            int digit = code - (int)Key.D0;
            keysym = shift ? shiftedDigits[digit] : (uint)('0' + digit);
            return true;
        }

        switch (key)
        {
            case Key.Space: keysym = 32; return true;
            case Key.OemSemicolon: keysym = shift ? ':' : ';'; return true;
            case Key.OemPlus: keysym = shift ? '+' : '='; return true;
            case Key.OemComma: keysym = shift ? '<' : ','; return true;
            case Key.OemMinus: keysym = shift ? '_' : '-'; return true;
            case Key.OemPeriod: keysym = shift ? '>' : '.'; return true;
            case Key.OemQuestion: keysym = shift ? '?' : '/'; return true;
            case Key.OemTilde: keysym = shift ? '~' : '`'; return true;
            case Key.OemOpenBrackets: keysym = shift ? '{' : '['; return true;
            case Key.OemPipe: keysym = shift ? '|' : '\\'; return true;
            case Key.OemCloseBrackets: keysym = shift ? '}' : ']'; return true;
            case Key.OemQuotes: keysym = shift ? '"' : '\''; return true;
            case Key.OemBackslash: keysym = shift ? '|' : '\\'; return true;
        }

        if (code >= (int)Key.NumPad0 && code <= (int)Key.NumPad9)
        {
            keysym = 0xFFB0u + (uint)(code - (int)Key.NumPad0);
            return true;
        }

        keysym = key switch
        {
            Key.Back => 0xFF08,
            Key.Tab => 0xFF09,
            Key.Enter => 0xFF0D,
            Key.Escape => 0xFF1B,
            Key.Home => 0xFF50,
            Key.Left => 0xFF51,
            Key.Up => 0xFF52,
            Key.Right => 0xFF53,
            Key.Down => 0xFF54,
            Key.PageUp => 0xFF55,
            Key.PageDown => 0xFF56,
            Key.End => 0xFF57,
            Key.Insert => 0xFF63,
            Key.Delete => 0xFFFF,
            Key.CapsLock => 0xFFE5,
            Key.LeftShift => 0xFFE1,
            Key.RightShift => 0xFFE2,
            Key.LeftCtrl => 0xFFE3,
            Key.RightCtrl => 0xFFE4,
            Key.LeftAlt => 0xFFE9,
            Key.RightAlt => 0xFFEA,
            Key.LWin => 0xFFEB,
            Key.RWin => 0xFFEC,
            Key.Apps => 0xFF67,
            Key.NumLock => 0xFF7F,
            Key.Scroll => 0xFF14,
            Key.PrintScreen => 0xFF61,
            Key.Pause => 0xFF13,
            Key.Multiply => 0xFFAA,
            Key.Add => 0xFFAB,
            Key.Subtract => 0xFFAD,
            Key.Decimal => 0xFFAE,
            Key.Divide => 0xFFAF,
            Key.F1 => 0xFFBE,
            Key.F2 => 0xFFBF,
            Key.F3 => 0xFFC0,
            Key.F4 => 0xFFC1,
            Key.F5 => 0xFFC2,
            Key.F6 => 0xFFC3,
            Key.F7 => 0xFFC4,
            Key.F8 => 0xFFC5,
            Key.F9 => 0xFFC6,
            Key.F10 => 0xFFC7,
            Key.F11 => 0xFFC8,
            Key.F12 => 0xFFC9,
            _ => 0u
        };
        return keysym != 0;
    }
}