using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace NetScan.Views.Behaviors;

/// <summary>
/// 页面进入动效：0.34 秒淡入 + 8px 轻微上移，缓动曲线为 Apple Design Skill 建议的
/// cubic-bezier(0.32, 0.72, 0, 1)。仅在系统允许动画时启用；开启“减少动态效果”后直接显示。
/// </summary>
public static class PageMotion
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled",
        typeof(bool),
        typeof(PageMotion),
        new PropertyMetadata(false, OnIsEnabledChanged));

    public static void SetIsEnabled(DependencyObject element, bool value) =>
        element.SetValue(IsEnabledProperty, value);

    public static bool GetIsEnabled(DependencyObject element) =>
        (bool)element.GetValue(IsEnabledProperty);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
        {
            return;
        }

        element.Loaded -= OnLoaded;
        if (e.NewValue is true)
        {
            element.Loaded += OnLoaded;
        }
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element)
        {
            return;
        }

        if (!SystemParameters.ClientAreaAnimation)
        {
            element.Opacity = 1;
            element.RenderTransform = Transform.Identity;
            return;
        }

        var translate = new TranslateTransform(0, 8);
        element.RenderTransform = translate;
        element.Opacity = 0;

        var ease = new CubicBezierEase(0.32, 0.72, 0, 1);
        var duration = new Duration(TimeSpan.FromMilliseconds(340));
        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, duration) { EasingFunction = ease });
    }
}

/// <summary>直接按 CSS cubic-bezier(x1, y1, x2, y2) 求值的 WPF 缓动函数（不做二次反转）。</summary>
internal sealed class CubicBezierEase : EasingFunctionBase
{
    private readonly double _x1;
    private readonly double _y1;
    private readonly double _x2;
    private readonly double _y2;

    public CubicBezierEase(double x1, double y1, double x2, double y2)
    {
        _x1 = x1;
        _y1 = y1;
        _x2 = x2;
        _y2 = y2;
        EasingMode = EasingMode.EaseIn;
    }

    public CubicBezierEase()
        : this(0.32, 0.72, 0, 1)
    {
    }

    protected override Freezable CreateInstanceCore() => new CubicBezierEase(_x1, _y1, _x2, _y2);

    protected override double EaseInCore(double normalizedTime)
    {
        if (normalizedTime <= 0)
        {
            return 0;
        }

        if (normalizedTime >= 1)
        {
            return 1;
        }

        double t = SolveT(normalizedTime);
        return Cubic(t, _y1, _y2);
    }

    private static double Cubic(double t, double p1, double p2)
    {
        double u = 1 - t;
        return (3 * u * u * t * p1) + (3 * u * t * t * p2) + (t * t * t);
    }

    private double SolveT(double x)
    {
        double lo = 0;
        double hi = 1;
        double t = x;
        for (int i = 0; i < 24; i++)
        {
            double current = Cubic(t, _x1, _x2);
            double error = current - x;
            if (Math.Abs(error) < 1e-6)
            {
                break;
            }

            if (error > 0)
            {
                hi = t;
            }
            else
            {
                lo = t;
            }

            t = (lo + hi) * 0.5;
        }

        return t;
    }
}