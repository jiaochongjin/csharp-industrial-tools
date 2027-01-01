using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Tools.Wpf.Common.Controls;

/// <summary>
/// 按关键字切段渲染的高亮文本控件：
/// 未命中片段继承所在 TextBlock 的前景色；命中片段使用高亮前景 + 底色（DynamicResource，跟随深 / 浅主题）。
/// 日志高亮使用黄色系（Brush.LogHighlightBg/Fg），侧边栏搜索等导航文字高亮需将 <see cref="UseNavigationHighlight"/>
/// 设为 true，改用青蓝系（Brush.NavSearchHighlightBg/Fg），避免与日志关键字高亮混色。
/// 一处文本内多处命中全部高亮，关键字清空即恢复普通文本。
/// </summary>
public sealed class HighlightTextBlock : TextBlock
{
    public static readonly DependencyProperty UseNavigationHighlightProperty =
        DependencyProperty.Register(
            nameof(UseNavigationHighlight),
            typeof(bool),
            typeof(HighlightTextBlock),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                OnRenderInputChanged));
    public static readonly DependencyProperty DisplayTextProperty =
        DependencyProperty.Register(
            nameof(DisplayText),
            typeof(string),
            typeof(HighlightTextBlock),
            new FrameworkPropertyMetadata(
                string.Empty,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                OnRenderInputChanged));

    public static readonly DependencyProperty KeywordProperty =
        DependencyProperty.Register(
            nameof(Keyword),
            typeof(string),
            typeof(HighlightTextBlock),
            new FrameworkPropertyMetadata(
                string.Empty,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                OnRenderInputChanged));

    /// <summary>完整日志文本（时间 + 等级 + 内容）。</summary>
    public string DisplayText
    {
        get => (string)GetValue(DisplayTextProperty);
        set => SetValue(DisplayTextProperty, value);
    }

    /// <summary>当前筛选关键字（空白表示不高亮）。</summary>
    public string Keyword
    {
        get => (string)GetValue(KeywordProperty);
        set => SetValue(KeywordProperty, value);
    }

    /// <summary>
    /// 是否用于侧边栏搜索等导航文字高亮。false（默认）= 日志高亮配色；true = 导航搜索独立配色。
    /// </summary>
    public bool UseNavigationHighlight
    {
        get => (bool)GetValue(UseNavigationHighlightProperty);
        set => SetValue(UseNavigationHighlightProperty, value);
    }

    private static void OnRenderInputChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((HighlightTextBlock)d).RebuildInlines();
    }

    private void RebuildInlines()
    {
        Inlines.Clear();

        string text = DisplayText ?? string.Empty;
        if (text.Length == 0)
        {
            return;
        }

        string keyword = (Keyword ?? string.Empty).Trim();
        if (keyword.Length == 0)
        {
            Inlines.Add(new Run(text));
            return;
        }

        int index = 0;
        while (index < text.Length)
        {
            int hit = text.IndexOf(keyword, index, StringComparison.OrdinalIgnoreCase);
            if (hit < 0)
            {
                Inlines.Add(new Run(text.Substring(index)));
                break;
            }

            if (hit > index)
            {
                Inlines.Add(new Run(text.Substring(index, hit - index)));
            }

            var highlightRun = new Run(text.Substring(hit, keyword.Length))
            {
                FontWeight = FontWeights.SemiBold
            };
            string backgroundKey = UseNavigationHighlight ? "Brush.NavSearchHighlightBg" : "Brush.LogHighlightBg";
            string foregroundKey = UseNavigationHighlight ? "Brush.NavSearchHighlightFg" : "Brush.LogHighlightFg";
            highlightRun.SetResourceReference(TextElement.BackgroundProperty, backgroundKey);
            highlightRun.SetResourceReference(TextElement.ForegroundProperty, foregroundKey);
            Inlines.Add(highlightRun);

            index = hit + keyword.Length;
        }
    }
}