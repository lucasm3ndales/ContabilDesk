using Avalonia;
using Avalonia.Controls;

namespace ContabilDesk.UI.Controls;

public class FillScrollViewer : ScrollViewer
{
    public static readonly StyledProperty<double> MinContentHeightProperty =
        AvaloniaProperty.Register<FillScrollViewer, double>(nameof(MinContentHeight));

    static FillScrollViewer()
    {
        AffectsMeasure<FillScrollViewer>(MinContentHeightProperty);
    }

    public double MinContentHeight
    {
        get => GetValue(MinContentHeightProperty);
        set => SetValue(MinContentHeightProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(ScrollViewer);

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Content is Control content && !double.IsInfinity(availableSize.Height))
        {
            content.Height = Math.Max(MinContentHeight, availableSize.Height);
        }

        return base.MeasureOverride(availableSize);
    }
}
