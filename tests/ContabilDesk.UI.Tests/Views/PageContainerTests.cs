using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.Views;

namespace ContabilDesk.UI.Tests.Views;

public class PageContainerTests
{
    private static (Window Window, Border Content) Show(double windowWidth, double maxContentWidth)
    {
        var content = new Border { Height = 100, Background = Avalonia.Media.Brushes.Red };
        var window = new Window { Width = windowWidth, Height = 400, Content = new PageContainer { MaxContentWidth = maxContentWidth, Content = content } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, content);
    }

    private static Rect Bounds(Window window, Control control) =>
        new(Avalonia.VisualExtensions.TranslatePoint(control, new Point(0, 0), window)!.Value, control.Bounds.Size);

    [AvaloniaFact]
    public void WideWindow_CentersTheContentAndLimitsItsWidth()
    {
        var (window, content) = Show(1600, 800);

        var bounds = Bounds(window, content);

        bounds.Width.Should().Be(800);
        bounds.X.Should().BeApproximately(400, 0.5);
        (window.Bounds.Width - bounds.Right).Should().BeApproximately(bounds.X, 0.5);
    }

    [AvaloniaFact]
    public void NarrowWindow_FillsTheSpaceKeepingThePadding()
    {
        var (window, content) = Show(500, 800);

        var bounds = Bounds(window, content);

        bounds.X.Should().Be(32);
        bounds.Width.Should().Be(436);
    }

    [AvaloniaFact]
    public void ExactlyAtTheLimit_HasNoExtraGap()
    {
        var (window, content) = Show(864, 800);

        var bounds = Bounds(window, content);

        bounds.X.Should().Be(32);
        bounds.Width.Should().Be(800);
    }

    [AvaloniaFact]
    public void DefaultLimitIsTheSharedPageWidth()
    {
        new PageContainer().MaxContentWidth.Should().Be(PageContainer.DefaultMaxContentWidth);
    }

    [AvaloniaFact]
    public void ResizingTheWindow_KeepsTheContentCentered()
    {
        var (window, content) = Show(1000, 600);
        window.Width = 1800;
        Dispatcher.UIThread.RunJobs();

        var bounds = Bounds(window, content);

        bounds.Width.Should().Be(600);
        bounds.X.Should().BeApproximately(600, 0.5);
    }
}
