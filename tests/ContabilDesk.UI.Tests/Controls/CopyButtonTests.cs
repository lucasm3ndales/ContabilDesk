using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using AwesomeAssertions;
using ContabilDesk.UI.Controls;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Tests.Controls;

public sealed class CopyButtonTests
{
    [AvaloniaFact]
    public async Task Click_CopiesTheTextAndSaysSo()
    {
        var button = new CopyButton { Text = "35111122233300018155", Label = "Copiar chave de acesso" };
        var window = new Window { Content = button };
        window.Show();
        var before = (button.Symbol, AutomationProperties.GetName(button));

        Click(window, button);

        (await window.Clipboard!.TryGetTextAsync()).Should().Be("35111122233300018155");
        before.Should().Be((FASymbol.Copy, "Copiar chave de acesso"));
        (button.Symbol, AutomationProperties.GetName(button)).Should().Be((FASymbol.Accept, CopyButton.CopiedMessage));
    }

    [AvaloniaFact]
    public async Task Feedback_GoesAwayAfterAWhile()
    {
        var button = new CopyButton { Text = "123", Label = "Copiar número da nota", FeedbackDuration = TimeSpan.FromMilliseconds(20) };
        var window = new Window { Content = button };
        window.Show();
        Click(window, button);

        await Task.Delay(200, Xunit.TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        (button.Symbol, AutomationProperties.GetName(button)).Should().Be((FASymbol.Copy, "Copiar número da nota"));
    }

    private static void Click(Window window, CopyButton button)
    {
        var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        Dispatcher.UIThread.RunJobs();
        window.MouseDown(center, MouseButton.Left);
        window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }
}
