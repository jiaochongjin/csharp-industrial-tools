using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Fins.AvaloniaApp.Infrastructure.Theme;
using Fins.AvaloniaApp.Infrastructure.Updates;
using Fins.AvaloniaApp.ViewModels;

namespace Fins.AvaloniaApp.Views.Pages;

public partial class AboutPage : UserControl
{
    private const string ReleasesApiUrl = "https://api.github.com/repos/jiaochongjin/csharp-industrial-tools/releases?per_page=50";
    private static readonly HttpClient Http = CreateHttpClient();
    private string? _latestReleaseUrl;

    public AboutPage()
    {
        InitializeComponent();
        BuildChangelog();
        AttachedToVisualTree += (_, _) =>
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            ThemeManager.ThemeChanged += OnThemeChanged;
            BuildChangelog();
        };
        DetachedFromVisualTree += (_, _) => ThemeManager.ThemeChanged -= OnThemeChanged;
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("OmronFinsTest-Updater");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    private void OnThemeChanged(object? sender, EventArgs e) => BuildChangelog();

    private void BuildChangelog()
    {
        ChangelogPanel.Children.Clear();
        foreach (ChangelogEntry entry in ChangelogData.Entries)
        {
            var border = new Border
            {
                Classes = { "info" },
                Child = BuildEntryContent(entry)
            };
            ChangelogPanel.Children.Add(border);
        }
    }

    private static Control BuildEntryContent(ChangelogEntry entry)
    {
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock
        {
            Text = entry.DisplayLabel,
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            Foreground = ThemeManager.GetBrush(entry.IsCurrent ? "Brush.Accent" : "Brush.Text"),
            TextWrapping = TextWrapping.Wrap
        });

        foreach (ChangelogItem item in entry.Items)
        {
            var block = new TextBlock
            {
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19,
                Foreground = ThemeManager.GetBrush("Brush.Sub")
            };
            block.Inlines!.Add(new Run
            {
                Text = item.HasCategory ? $"· [{item.Category}] {item.Text}" : $"· {item.Text}",
                Foreground = ThemeManager.GetBrush("Brush.Sub")
            });
            panel.Children.Add(block);
        }

        return panel;
    }

    private async void OnCheckUpdateClick(object? sender, RoutedEventArgs e)
    {
        CheckUpdateButton.IsEnabled = false;
        UpdateResultText.Text = "正在检查更新…";
        try
        {
            string json = await Http.GetStringAsync(ReleasesApiUrl);
            using JsonDocument doc = JsonDocument.Parse(json);
            Version current = Version.Parse(MainViewModel.AppVersion);
            (Version Version, string Tag, string Url)? best = null;

            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                if (item.TryGetProperty("draft", out var draft) && draft.GetBoolean())
                {
                    continue;
                }

                string tag = item.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? string.Empty : string.Empty;
                const string prefix = "OmronFinsTest-v";
                if (!tag.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!Version.TryParse(tag[prefix.Length..], out Version? version))
                {
                    continue;
                }

                if (best is null || version > best.Value.Version)
                {
                    string url = item.TryGetProperty("html_url", out var urlEl) ? urlEl.GetString() ?? string.Empty : string.Empty;
                    best = (version, tag, url);
                }
            }

            if (best is null)
            {
                UpdateResultText.Text = "未找到已发布的版本";
                return;
            }

            _latestReleaseUrl = best.Value.Url;
            OpenReleaseButton.IsEnabled = !string.IsNullOrWhiteSpace(_latestReleaseUrl);
            if (best.Value.Version > current)
            {
                UpdateResultText.Text = $"发现新版本：{best.Value.Tag}（当前 v{current}）";
            }
            else if (best.Value.Version == current)
            {
                UpdateResultText.Text = $"当前已是最新版本 v{current}";
            }
            else
            {
                UpdateResultText.Text = $"当前版本 v{current} 高于线上最新发布 {best.Value.Tag}";
            }
        }
        catch (Exception ex)
        {
            UpdateResultText.Text = "检查更新失败：" + ex.Message;
        }
        finally
        {
            CheckUpdateButton.IsEnabled = true;
        }
    }

    private void OnOpenReleaseClick(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_latestReleaseUrl))
        {
            return;
        }

        try
        {
            OpenUrl(_latestReleaseUrl);
        }
        catch
        {
            // 忽略浏览器启动失败
        }
    }

    private static void OpenUrl(string url)
    {
        if (OperatingSystem.IsWindows())
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        else if (OperatingSystem.IsMacOS())
        {
            Process.Start(new ProcessStartInfo("open", $"\"{url}\"") { UseShellExecute = true });
        }
        else
        {
            Process.Start(new ProcessStartInfo("xdg-open", $"\"{url}\"") { UseShellExecute = true });
        }
    }
}