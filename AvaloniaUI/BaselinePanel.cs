using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AvaloniaUI;


/// Horizontal row that aligns children on a shared text baseline.
public class BaselinePanel : Panel {
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<BaselinePanel, double>(nameof(Spacing));

    public double Spacing {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    static double Baseline (Control child) {
        if (child is TextBlock tb && !string.IsNullOrEmpty(tb.Text)) {
            FormattedText text = new FormattedText(
                tb.Text,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch),
                tb.FontSize,
                Brushes.Black);
            return text.Baseline;
        }
        return child.DesiredSize.Height * 0.8;
    }

    protected override Size MeasureOverride (Size availableSize) {
        double width = 0;
        double maxBaseline = 0;
        double maxBelow = 0;
        bool first = true;
        foreach (Control child in Children) {
            if (!child.IsVisible) continue;
            child.Measure(Size.Infinity);
            double baseline = Baseline(child);
            maxBaseline = Math.Max(maxBaseline, baseline);
            maxBelow = Math.Max(maxBelow, child.DesiredSize.Height - baseline);
            if (!first) width += Spacing;
            first = false;
            width += child.DesiredSize.Width;
        }
        return new Size(width, maxBaseline + maxBelow);
    }

    protected override Size ArrangeOverride (Size finalSize) {
        double maxBaseline = 0;
        foreach (Control child in Children) {
            if (!child.IsVisible) continue;
            maxBaseline = Math.Max(maxBaseline, Baseline(child));
        }
        double x = 0;
        bool first = true;
        foreach (Control child in Children) {
            if (!child.IsVisible) continue;
            if (!first) x += Spacing;
            first = false;
            double y = maxBaseline - Baseline(child);
            child.Arrange(new Rect(x, y, child.DesiredSize.Width, child.DesiredSize.Height));
            x += child.DesiredSize.Width;
        }
        return finalSize;
    }
}
