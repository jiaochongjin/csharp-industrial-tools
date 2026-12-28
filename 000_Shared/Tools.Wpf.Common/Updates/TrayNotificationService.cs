using System.Drawing;
using System.IO;
using System.Windows;
using Application = System.Windows.Application;

namespace Tools.Wpf.Common.Updates;

/// <summary>
/// 系统通知（公共实现）：用 Windows 托盘气泡通知（NotifyIcon.ShowBalloonTip）实现，
/// 在 Win10/11 上以系统通知形式展示；点击通知触发传入的回调（例如打开发布页面）。
/// 图标取自应用程序包内的 Assets/app.ico，托盘图标随程序存活。
/// </summary>
public sealed class TrayNotificationService : INotificationService, IDisposable
{
    private readonly string _appDisplayName;
    private System.Windows.Forms.NotifyIcon? _notifyIcon;
    private Action? _onClick;

    /// <param name="appDisplayName">软件显示名，用作托盘图标提示文字。</param>
    public TrayNotificationService(string appDisplayName)
    {
        _appDisplayName = appDisplayName;
    }

    public void Notify(string title, string message, Action? onClick = null)
    {
        if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => Notify(title, message, onClick));
            return;
        }

        EnsureIcon();
        _onClick = onClick;
        _notifyIcon!.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.BalloonTipIcon = System.Windows.Forms.ToolTipIcon.Info;
        _notifyIcon.ShowBalloonTip(8000);
    }

    private void EnsureIcon()
    {
        if (_notifyIcon is not null)
        {
            return;
        }

        var icon = new System.Windows.Forms.NotifyIcon
        {
            Text = _appDisplayName,
            Visible = true
        };

        try
        {
            Stream? stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"))?.Stream;
            if (stream is not null)
            {
                using var image = new Icon(stream);
                icon.Icon = (Icon)image.Clone();
            }
        }
        catch (Exception)
        {
            // 图标资源读取失败时保留系统默认图标，不影响通知
        }

        icon.BalloonTipClicked += (_, _) => _onClick?.Invoke();
        icon.DoubleClick += (_, _) => _onClick?.Invoke();
        _notifyIcon = icon;
    }

    public void Dispose()
    {
        if (_notifyIcon is null)
        {
            return;
        }

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _notifyIcon = null;
    }
}