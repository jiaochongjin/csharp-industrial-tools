using System.Windows;
using System.Windows.Controls;
using Application = System.Windows.Application;

namespace Tools.Wpf.Common.Updates;

/// <summary>
/// 公共“更新内容”弹窗：顶部下拉框选择不同版本，下方显示所选版本的更新内容。
/// </summary>
public partial class ChangelogDialog : Window
{
    private readonly IReadOnlyList<ChangelogEntry> _entries;

    public ChangelogDialog(string appDisplayName, IReadOnlyList<ChangelogEntry> entries)
    {
        _entries = entries ?? Array.Empty<ChangelogEntry>();
        InitializeComponent();

        Title = string.IsNullOrWhiteSpace(appDisplayName) ? "更新内容" : $"更新内容 - {appDisplayName}";
        VersionBox.ItemsSource = _entries;
        if (_entries.Count > 0)
        {
            VersionBox.SelectedIndex = 0;
            ShowEntry(_entries[0]);
        }
        else
        {
            VersionTitleText.Text = "暂无更新内容";
            MetaText.Text = string.Empty;
        }
    }

    /// <summary>以当前活动窗口为父窗口打开弹窗（模态）。</summary>
    public static void Show(Window? owner, string appDisplayName, IReadOnlyList<ChangelogEntry>? entries)
    {
        var dialog = new ChangelogDialog(appDisplayName, entries ?? Array.Empty<ChangelogEntry>());
        var parent = owner ?? Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        if (parent is not null && !ReferenceEquals(parent, dialog))
        {
            dialog.Owner = parent;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        dialog.ShowDialog();
    }

    private void OnVersionSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (VersionBox.SelectedItem is ChangelogEntry entry)
        {
            ShowEntry(entry);
        }
    }

    private void ShowEntry(ChangelogEntry entry)
    {
        VersionTitleText.Text = entry.VersionTitle;
        MetaText.Text = entry.MetaText;
        ItemsList.ItemsSource = entry.Items;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}