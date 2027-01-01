using System.Windows;
using System.Windows.Input;
using Tools.Wpf.Common.Controls;
using Wpf.Ui.Controls;
using TextBlock = System.Windows.Controls.TextBlock;
using TextBox = System.Windows.Controls.TextBox;

namespace Tools.Wpf.Common.Behaviors;

/// <summary>
/// 侧边栏“搜索页面”公共行为：给导航项配好搜索框后，输入关键字即按页面名称 / 关键词过滤左侧导航项，
/// 命中的文字由 HighlightTextBlock 高亮，并强制切到导航搜索专用配色（与日志搜索高亮颜色区分）；
/// 无匹配时显示“没有匹配的页面”；回车进入第一个匹配页，Esc 清空。
/// 各软件只需在 MainWindow 构造函数里调用一次：
/// <c>NavSearchHelper.Attach(RootNavigation, NavSearchBox, NavSearchEmptyHint);</c>
/// </summary>
public static class NavSearchHelper
{
    private static readonly Dictionary<string, string[]> DefaultKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["日志"] = ["log", "筛选", "级别", "关键字", "目录", "错误"],
        ["关于"] = ["about", "版本", "更新", "检查更新", "发布日期", "新版本"],
    };

    /// <summary>把搜索框绑定到导航栏的过滤 / 高亮 / 回车跳转 / Esc 清空。</summary>
    public static void Attach(NavigationView nav, TextBox searchBox, TextBlock? emptyHint = null, IDictionary<string, string[]>? extraKeywords = null)
    {
        var entries = new List<(NavigationViewItem Item, string Label, Type? PageType)>();
        foreach (NavigationViewItem item in nav.MenuItems.OfType<NavigationViewItem>())
        {
            string label = ResolveLabel(item);
            if (item.Content is DependencyObject contentRoot && FindHighlightTextBlock(contentRoot) is { } highlight)
            {
                // 导航高亮必须使用独立于日志高亮的配色，避免同一控件在日志页与侧边栏混用黄色高亮。
                highlight.UseNavigationHighlight = true;
            }

            entries.Add((item, label, item.TargetPageType));
        }

        void Apply()
        {
            string query = (searchBox.Text ?? string.Empty).Trim();
            int visibleCount = 0;
            foreach ((NavigationViewItem item, string label, Type? _) in entries)
            {
                bool matched = query.Length == 0 ||
                               label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                               MatchesKeywords(label, query, extraKeywords);
                item.Visibility = matched ? Visibility.Visible : Visibility.Collapsed;
                if (matched)
                {
                    visibleCount++;
                }
            }

            if (emptyHint is not null)
            {
                emptyHint.Visibility = visibleCount == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        searchBox.TextChanged += (_, _) => Apply();
        searchBox.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                searchBox.Text = string.Empty;
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                (NavigationViewItem Item, string _, Type? PageType) first = entries.FirstOrDefault(x => x.Item.Visibility == Visibility.Visible);
                if (first.Item is not null && first.PageType is not null)
                {
                    nav.Navigate(first.PageType);
                    first.Item.IsActive = true;
                }

                e.Handled = true;
            }
        };

        Apply();
    }

    private static string ResolveLabel(NavigationViewItem item)
    {
        if (item.Content is HighlightTextBlock highlight)
        {
            return highlight.DisplayText;
        }

        // “关于”等导航项在文字旁带有更新状态提示时，Content 是 Grid 容器，需要递归查找其中的高亮文本块。
        if (item.Content is DependencyObject root && FindHighlightTextBlock(root) is { } nested)
        {
            return nested.DisplayText;
        }

        return item.Content?.ToString() ?? string.Empty;
    }

    private static HighlightTextBlock? FindHighlightTextBlock(DependencyObject node)
    {
        if (node is HighlightTextBlock highlight)
        {
            return highlight;
        }

        foreach (object child in LogicalTreeHelper.GetChildren(node))
        {
            if (child is DependencyObject dependencyObject && FindHighlightTextBlock(dependencyObject) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static bool MatchesKeywords(string label, string query, IDictionary<string, string[]>? extraKeywords)
    {
        IEnumerable<string> keywords = DefaultKeywords
            .Where(pair => label.Contains(pair.Key, StringComparison.OrdinalIgnoreCase))
            .SelectMany(pair => pair.Value);

        if (extraKeywords is not null)
        {
            foreach (KeyValuePair<string, string[]> pair in extraKeywords)
            {
                if (label.Contains(pair.Key, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(pair.Key, label, StringComparison.OrdinalIgnoreCase))
                {
                    keywords = keywords.Concat(pair.Value);
                }
            }
        }

        return keywords.Any(keyword => keyword.Contains(query, StringComparison.OrdinalIgnoreCase));
    }
}