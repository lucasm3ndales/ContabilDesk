using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.UI.Controls;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Tests.Views;

public class NoticeTests
{
    private static Window Show(Notice notice)
    {
        var window = new Window { Content = notice, Width = 600, Height = 200 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [AvaloniaTheory]
    [InlineData(NoticeKind.Info, ":info")]
    [InlineData(NoticeKind.Warning, ":warning")]
    [InlineData(NoticeKind.Error, ":error")]
    public void Kind_SetsMatchingStyleClassOnly(NoticeKind kind, string expected)
    {
        var notice = new Notice { Kind = kind };

        var active = new[] { ":info", ":warning", ":error" }.Where(name => notice.Classes.Contains(name)).ToList();

        active.Should().Equal(expected);
    }

    [AvaloniaFact]
    public void Kind_ChangesTheIcon()
    {
        var info = new Notice { Kind = NoticeKind.Info };
        var warning = new Notice { Kind = NoticeKind.Warning };
        var error = new Notice { Kind = NoticeKind.Error };

        new[] { info.Symbol, warning.Symbol, error.Symbol }.Distinct().Should().HaveCount(3);

        info.Kind = NoticeKind.Error;
        info.Symbol.Should().Be(error.Symbol);
        info.Classes.Contains(":info").Should().BeFalse();
    }

    [AvaloniaFact]
    public void Render_ShowsIconTitleMessageAndAction()
    {
        var notice = new Notice
        {
            Kind = NoticeKind.Warning,
            Title = "Nenhuma empresa cadastrada",
            Message = "Cadastre uma empresa.",
            Content = new Button { Content = "Ir" }
        };

        var window = Show(notice);

        var texts = window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList();
        texts.Should().Contain(["Nenhuma empresa cadastrada", "Cadastre uma empresa.", "Ir"]);
        window.GetVisualDescendants().OfType<FASymbolIcon>().Should().ContainSingle().Which.Symbol.Should().Be(FASymbol.ImportantFilled);
    }

    [AvaloniaFact]
    public void Render_HidesEmptyTitleAndMessage()
    {
        var window = Show(new Notice { Message = "Só mensagem" });

        var texts = window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList();
        texts.Should().Equal("Só mensagem");
    }

    [AvaloniaFact]
    public void Action_StaysOnTheRightByDefault()
    {
        var notice = new Notice { Title = "Título", Message = "Mensagem", Content = new Button { Content = "Ação" } };
        var window = Show(notice);
        var button = window.GetVisualDescendants().OfType<Button>().Single();
        var message = window.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == "Mensagem");

        Avalonia.VisualExtensions.TranslatePoint(button, new Avalonia.Point(0, 0), window)!.Value.X
            .Should().BeGreaterThan(Avalonia.VisualExtensions.TranslatePoint(message, new Avalonia.Point(0, 0), window)!.Value.X);
    }
}
