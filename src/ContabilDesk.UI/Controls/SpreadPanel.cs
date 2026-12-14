using Avalonia;
using Avalonia.Controls;

namespace ContabilDesk.UI.Controls;

public class SpreadPanel : Panel
{
    private const double Spacing = 12;

    private bool _isStacked;

    protected override Size MeasureOverride(Size availableSize)
    {
        var (start, end) = (Children[0], Children[1]);
        start.Measure(Size.Infinity);
        end.Measure(Size.Infinity);
        var width = start.DesiredSize.Width + end.DesiredSize.Width
            + (start.DesiredSize.Width > 0 && end.DesiredSize.Width > 0 ? Spacing : 0);
        _isStacked = width > availableSize.Width;

        if (!_isStacked)
        {
            return new Size(width, Math.Max(start.DesiredSize.Height, end.DesiredSize.Height));
        }

        var bounded = new Size(availableSize.Width, double.PositiveInfinity);
        start.Measure(bounded);
        end.Measure(bounded);
        var gap = start.DesiredSize.Height > 0 && end.DesiredSize.Height > 0 ? Spacing / 2 : 0;
        return new Size(availableSize.Width, start.DesiredSize.Height + gap + end.DesiredSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (start, end) = (Children[0], Children[1]);
        var endWidth = Math.Min(end.DesiredSize.Width, finalSize.Width);

        if (_isStacked)
        {
            start.Arrange(new Rect(0, 0, finalSize.Width, start.DesiredSize.Height));
            end.Arrange(new Rect(finalSize.Width - endWidth, finalSize.Height - end.DesiredSize.Height, endWidth, end.DesiredSize.Height));
        }
        else
        {
            start.Arrange(new Rect(0, 0, Math.Max(0, finalSize.Width - endWidth), finalSize.Height));
            end.Arrange(new Rect(finalSize.Width - endWidth, 0, endWidth, finalSize.Height));
        }

        return finalSize;
    }
}
