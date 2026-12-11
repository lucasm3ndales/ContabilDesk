using Avalonia;
using Avalonia.Controls;

namespace ContabilDesk.UI.Controls;

public class PageContainer : ContentControl
{
    public const double DefaultMaxContentWidth = 1280;

    public static readonly StyledProperty<double> MaxContentWidthProperty =
        AvaloniaProperty.Register<PageContainer, double>(nameof(MaxContentWidth), DefaultMaxContentWidth);

    public double MaxContentWidth
    {
        get => GetValue(MaxContentWidthProperty);
        set => SetValue(MaxContentWidthProperty, value);
    }
}
