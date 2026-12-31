using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Fins.Core.Sequencing;
using Fins.TestApp.ViewModels;
using Fins.TestApp.Views.Windows;
using Microsoft.Win32;

namespace Fins.TestApp.Views.Pages;

public partial class SequencePage : Page
{
    public SequencePage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OnNewSequenceClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        string? title = PromptSequenceName(vm.SuggestNextSequenceName());
        if (title is not null)
        {
            vm.CreateSequence(title);
        }

        e.Handled = true;
    }

    /// <summary>新建序列名称输入框：默认填下一个轴代号名称（如“轴 C 测试序列”），用户可改成任意名称。</summary>
    private string? PromptSequenceName(string defaultName) => PromptText("新建测试序列", "序列名称", defaultName);

    private string? PromptRename(string currentName) => PromptText("重命名测试序列", "新名称", currentName);

    private string? PromptText(string title, string label, string initialText)
    {
        var box = new TextBox
        {
            Text = initialText,
            MinWidth = 320,
            Padding = new Thickness(8, 5, 8, 5),
            FontSize = 13,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        var okButton = new Button { Content = "创建", IsDefault = true, MinWidth = 80, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
        var cancelButton = new Button { Content = "取消", IsCancel = true, MinWidth = 80, Padding = new Thickness(12, 5, 12, 5) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(okButton);
        buttons.Children.Add(cancelButton);

        var panel = new StackPanel { Margin = new Thickness(20, 18, 20, 18) };
        panel.Children.Add(new TextBlock { Text = label, FontSize = 12.5, Foreground = Brushes.Gray, Margin = new Thickness(0, 0, 0, 6) });
        panel.Children.Add(box);
        panel.Children.Add(buttons);

        var dialog = new Window
        {
            Title = title,
            Owner = Window.GetWindow(this),
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            Content = panel
        };

        string? result = null;
        okButton.Click += (_, _) =>
        {
            string value = box.Text.Trim();
            if (value.Length == 0)
            {
                box.Focus();
                return;
            }

            result = value;
            dialog.DialogResult = true;
        };
        dialog.Loaded += (_, _) =>
        {
            box.Focus();
            box.SelectAll();
        };

        return dialog.ShowDialog() == true ? result : null;
    }

    private void OnOpenSequenceClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        string sequencesDirectory = SequenceLibraryStore.GetSequencesDirectory(vm.ConfigDirectory);
        var dialog = new OpenFileDialog
        {
            Title = "打开测试序列",
            Filter = "测试序列 (*.json)|*.json|所有文件 (*.*)|*.*",
            InitialDirectory = Directory.Exists(sequencesDirectory) ? sequencesDirectory
                : Directory.Exists(vm.ConfigDirectory) ? vm.ConfigDirectory : string.Empty,
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            vm.OpenSequenceFromFile(dialog.FileName);
        }

        e.Handled = true;
    }

    /// <summary>右键序列卡片弹出菜单：编辑（打开独立编辑窗口）与删除（确认后移除卡片并删除 JSON 文件）。</summary>
    private void OnSequenceCardMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: AxisSequenceViewModel axis } element
            || DataContext is not MainViewModel vm)
        {
            return;
        }

        var menu = new ContextMenu
        {
            PlacementTarget = element,
            Placement = PlacementMode.MousePoint
        };
        var editItem = new MenuItem { Header = "编辑", IsEnabled = axis.CanManageSequence };
        editItem.Click += (_, _) => OpenEditorWindow(vm, axis);
        var renameItem = new MenuItem { Header = "重命名", IsEnabled = axis.CanManageSequence };
        renameItem.Click += (_, _) =>
        {
            string? newTitle = PromptRename(axis.Title);
            if (!string.IsNullOrWhiteSpace(newTitle))
            {
                vm.RenameSequence(axis, newTitle);
            }
        };
        var deleteItem = new MenuItem { Header = "删除", IsEnabled = axis.CanManageSequence };
        deleteItem.Click += (_, _) =>
        {
            var result = MessageBox.Show(
                Window.GetWindow(this),
                $"确定删除测试序列「{axis.Title}」？\n对应文件也会被删除。",
                "删除测试序列",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (result == MessageBoxResult.Yes)
            {
                vm.DeleteSequence(axis);
            }
        };
        menu.Items.Add(editItem);
        menu.Items.Add(renameItem);
        menu.Items.Add(deleteItem);
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void OpenEditorWindow(MainViewModel vm, AxisSequenceViewModel axis)
    {
        vm.EditSequence(axis);
        var window = new SequenceEditorWindow(axis);
        if (Window.GetWindow(this) is { } owner)
        {
            window.Owner = owner;
        }

        try
        {
            window.ShowDialog();
        }
        finally
        {
            vm.CloseSequenceEditor();
        }
    }
}
