using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Fins.AvaloniaApp.ViewModels;
using Fins.AvaloniaApp.Views.Windows;
using Fins.Core.Sequencing;

namespace Fins.AvaloniaApp.Views.Pages;

public partial class SequencePage : UserControl
{
    public SequencePage()
    {
        InitializeComponent();
    }

    private async void OnNewSequenceClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        string? title = await PromptSequenceNameAsync(vm.SuggestNextSequenceName());
        if (title is not null)
        {
            vm.CreateSequence(title);
        }

        e.Handled = true;
    }

    /// <summary>新建序列名称输入框：默认填下一个轴代号名称（如“轴 C 测试序列”），用户可改成任意名称。</summary>
    private Task<string?> PromptSequenceNameAsync(string defaultName) =>
        PromptTextAsync("新建测试序列", "序列名称", defaultName);

    private Task<string?> PromptRenameAsync(string currentName) =>
        PromptTextAsync("重命名测试序列", "新名称", currentName);

    private async Task<string?> PromptTextAsync(string title, string label, string initialText)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;

        var box = new TextBox
        {
            Text = initialText,
            MinWidth = 320,
            Padding = new Thickness(8, 5, 8, 5),
            FontSize = 13,
            VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
        var okButton = new Button { Content = "确定", IsDefault = true, MinWidth = 80, Padding = new Thickness(12, 5, 12, 5) };
        var cancelButton = new Button { Content = "取消", IsCancel = true, MinWidth = 80, Padding = new Thickness(12, 5, 12, 5) };
        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 14, 0, 0)
        };
        buttons.Children.Add(okButton);
        buttons.Children.Add(cancelButton);

        var panel = new StackPanel { Margin = new Thickness(20, 18, 20, 18), Spacing = 6 };
        panel.Children.Add(new TextBlock { Text = label, FontSize = 12.5, Foreground = Avalonia.Media.Brushes.Gray });
        panel.Children.Add(box);
        panel.Children.Add(buttons);

        var dialog = new Window
        {
            Title = title,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            ShowInTaskbar = false,
            Content = panel
        };

        string? result = null;
        okButton.Click += (_, _) =>
        {
            string value = box.Text?.Trim() ?? string.Empty;
            if (value.Length == 0)
            {
                box.Focus();
                return;
            }

            result = value;
            dialog.Close();
        };
        cancelButton.Click += (_, _) => dialog.Close();
        dialog.Opened += (_, _) =>
        {
            box.Focus();
            box.SelectAll();
        };

        if (owner is not null)
        {
            await dialog.ShowDialog(owner);
        }
        else
        {
            dialog.Show();
        }

        return result;
    }

    private async Task<bool> ConfirmDeleteAsync(string sequenceTitle)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;

        var confirmButton = new Button { Content = "删除", MinWidth = 80, Padding = new Thickness(12, 5, 12, 5) };
        var cancelButton = new Button { Content = "取消", IsCancel = true, MinWidth = 80, Padding = new Thickness(12, 5, 12, 5) };
        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 16, 0, 0)
        };
        buttons.Children.Add(confirmButton);
        buttons.Children.Add(cancelButton);

        var panel = new StackPanel { Margin = new Thickness(20, 18, 20, 18), Spacing = 6 };
        panel.Children.Add(new TextBlock
        {
            Text = $"确定删除测试序列「{sequenceTitle}」？\n对应文件也会被删除。",
            FontSize = 12.5,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });
        panel.Children.Add(buttons);

        var dialog = new Window
        {
            Title = "删除测试序列",
            Width = 420,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            ShowInTaskbar = false,
            Content = panel
        };

        bool result = false;
        confirmButton.Click += (_, _) =>
        {
            result = true;
            dialog.Close();
        };
        cancelButton.Click += (_, _) => dialog.Close();

        if (owner is not null)
        {
            await dialog.ShowDialog(owner);
        }
        else
        {
            dialog.Show();
        }

        return result;
    }

    private async void OnOpenSequenceClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        string sequencesDirectory = SequenceLibraryStore.GetSequencesDirectory(vm.ConfigDirectory);
        string initialDirectory = Directory.Exists(sequencesDirectory) ? sequencesDirectory : vm.ConfigDirectory;
        IStorageFolder? startFolder = Directory.Exists(initialDirectory)
            ? await top.StorageProvider.TryGetFolderFromPathAsync(initialDirectory)
            : null;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "打开测试序列",
            AllowMultiple = false,
            SuggestedStartLocation = startFolder,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("测试序列") { Patterns = new[] { "*.json" } }
            }
        });
        if (files.Count == 0)
        {
            return;
        }

        string? path = files[0].TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(path))
        {
            vm.OpenSequenceFromFile(path);
        }

        e.Handled = true;
    }

    /// <summary>右键序列卡片菜单：编辑（弹出独立编辑窗口）、重命名、删除。</summary>
    private void OnSequenceCardContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Control { DataContext: AxisSequenceViewModel axis } control
            || DataContext is not MainViewModel vm)
        {
            return;
        }

        var menu = new ContextMenu { Placement = PlacementMode.Pointer };
        var editItem = new MenuItem { Header = "编辑", IsEnabled = axis.CanManageSequence };
        editItem.Click += async (_, _) => await OpenEditorWindowAsync(vm, axis);
        var renameItem = new MenuItem { Header = "重命名", IsEnabled = axis.CanManageSequence };
        renameItem.Click += async (_, _) =>
        {
            string? newTitle = await PromptRenameAsync(axis.Title);
            if (!string.IsNullOrWhiteSpace(newTitle))
            {
                vm.RenameSequence(axis, newTitle);
            }
        };
        var deleteItem = new MenuItem { Header = "删除", IsEnabled = axis.CanManageSequence };
        deleteItem.Click += async (_, _) =>
        {
            if (await ConfirmDeleteAsync(axis.Title))
            {
                vm.DeleteSequence(axis);
            }
        };
        menu.Items.Add(editItem);
        menu.Items.Add(renameItem);
        menu.Items.Add(deleteItem);
        menu.Open(control);
        e.Handled = true;
    }

    private async Task OpenEditorWindowAsync(MainViewModel vm, AxisSequenceViewModel axis)
    {
        vm.EditSequence(axis);
        var window = new SequenceEditorWindow(axis);
        try
        {
            if (TopLevel.GetTopLevel(this) is Window owner)
            {
                await window.ShowDialog(owner);
            }
            else
            {
                window.Show();
            }
        }
        finally
        {
            vm.CloseSequenceEditor();
        }
    }
}
