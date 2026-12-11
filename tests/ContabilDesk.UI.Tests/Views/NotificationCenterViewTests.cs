using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.Views;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Tests.Views;

public class NotificationCenterViewTests
{
    private readonly TestContext _context = new();

    private async Task<MainWindow> ShowAsync()
    {
        var window = new MainWindow { DataContext = _context.MainWindow };
        window.Show();
        await _context.MainWindow.StartAsync();
        Pump();
        return window;
    }

    private static void Pump()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static Point Center(Visual visual, Visual relativeTo)
    {
        var size = visual.Bounds.Size;
        return Avalonia.VisualExtensions.TranslatePoint(visual, new Point(size.Width / 2, size.Height / 2), relativeTo)!.Value;
    }

    private static void Click(MainWindow window, Visual target)
    {
        var point = Center(target, window);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Pump();
    }

    private static Button Bell(MainWindow window) =>
        window.GetVisualDescendants().OfType<NotificationBellView>().Single().GetVisualDescendants().OfType<Button>().First();

    private static Border Panel(MainWindow window) =>
        window.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "Panel");

    [AvaloniaFact]
    public async Task Bell_IsAlwaysVisibleEvenOnPagesWithoutTheSelectionBar()
    {
        var window = await ShowAsync();

        _context.MainWindow.ShowSelectionBar.Should().BeFalse();
        var bell = Bell(window);
        bell.IsEffectivelyVisible.Should().BeTrue();
        ToolTip.GetTip(bell).Should().Be("Notificações");
        bell.Bounds.Width.Should().BeGreaterThan(0);
    }

    [AvaloniaFact]
    public async Task Bell_ShowsTheUnreadBadgeAndHidesItWhenEverythingIsRead()
    {
        var window = await ShowAsync();
        var badge = window.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "Badge");
        badge.IsVisible.Should().BeFalse();

        await _context.Notifications.PublishAsync(NotificationKind.Info, "a", highlight: false);
        await _context.Notifications.PublishAsync(NotificationKind.Info, "b", highlight: false);
        Pump();

        badge.IsVisible.Should().BeTrue();
        badge.GetVisualDescendants().OfType<TextBlock>().Single().Text.Should().Be("2");
        ToolTip.GetTip(Bell(window)).Should().Be("Notificações (2 não lidas)");

        await _context.NotificationCenter.MarkAllReadCommand.ExecuteAsync(null);
        Pump();

        badge.IsVisible.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Badge_StaysEntirelyInsideTheBellAreaAndTheBellKeepsADistanceFromTheEdge()
    {
        await _context.Notifications.PublishAsync(NotificationKind.Info, "a", highlight: false);
        var window = await ShowAsync();
        var bellView = window.GetVisualDescendants().OfType<NotificationBellView>().Single();
        var badge = bellView.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "Badge");

        var origin = Avalonia.VisualExtensions.TranslatePoint(badge, new Point(0, 0), bellView)!.Value;

        origin.X.Should().BeGreaterThanOrEqualTo(0);
        origin.Y.Should().BeGreaterThanOrEqualTo(0);
        (origin.X + badge.Bounds.Width).Should().BeLessThanOrEqualTo(bellView.Bounds.Width);
        (origin.Y + badge.Bounds.Height).Should().BeLessThanOrEqualTo(bellView.Bounds.Height);
        (window.Bounds.Width - Avalonia.VisualExtensions.TranslatePoint(bellView, new Point(bellView.Bounds.Width, 0), window)!.Value.X)
            .Should().BeGreaterThanOrEqualTo(24);
    }

    [AvaloniaFact]
    public async Task ClickingTheBell_OpensThePanelWithTheHistoryAndClickingAgainClosesIt()
    {
        await _context.Notifications.PublishAsync(NotificationKind.Success, "Empresa cadastrada", "Padaria", highlight: false);
        var window = await ShowAsync();
        Panel(window).IsVisible.Should().BeFalse();

        Click(window, Bell(window));

        Panel(window).IsEffectivelyVisible.Should().BeTrue();
        var texts = Panel(window).GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToList();
        texts.Should().Contain(["Notificações", "Empresa cadastrada", "Padaria"]);

        Click(window, Bell(window));

        Panel(window).IsVisible.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Panel_ShowsTheEmptyStateWhenThereIsNothing()
    {
        var window = await ShowAsync();

        Click(window, Bell(window));

        Panel(window).GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible)
            .Select(text => text.Text).Should().Contain("Nenhuma notificação");
    }

    [AvaloniaFact]
    public async Task ClickingOutsideThePanel_ClosesIt()
    {
        var window = await ShowAsync();
        Click(window, Bell(window));
        Panel(window).IsEffectivelyVisible.Should().BeTrue();

        var outside = new Point(window.Bounds.Width * 0.45, window.Bounds.Height * 0.5);
        window.MouseDown(outside, MouseButton.Left);
        window.MouseUp(outside, MouseButton.Left);
        Pump();

        _context.NotificationCenter.IsOpen.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task ClickingAnItem_MarksItAsRead()
    {
        await _context.Notifications.PublishAsync(NotificationKind.Info, "Aviso", highlight: false);
        var window = await ShowAsync();
        Click(window, Bell(window));
        var item = Panel(window).GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("notification-item"));

        Click(window, item);

        _context.NotificationCenter.UnreadCount.Should().Be(0);
        _context.NotificationCenter.Items.Single().IsUnread.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Escape_ClosesThePanelFirstWithoutTriggeringBackOnTheForm()
    {
        var window = await ShowAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        _context.Companies.Form!.LegalName = "Rascunho";
        Pump();
        Click(window, Bell(window));

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Pump();

        _context.NotificationCenter.IsOpen.Should().BeFalse();
        _context.Companies.IsEditing.Should().BeTrue();
        _context.Dialogs.Confirmations.Should().BeEmpty();
    }

    [AvaloniaFact]
    public async Task PanelHeader_HasIconOnlyActionsWithTooltips()
    {
        var window = await ShowAsync();
        Click(window, Bell(window));

        var labels = Panel(window).GetVisualDescendants().OfType<IconOnlyButton>().Select(button => button.Label).ToList();

        labels.Should().Equal("Marcar tudo como lido", "Limpar notificações", "Fechar");
    }

    [AvaloniaFact]
    public async Task Toast_AppearsAsAnIconNoticeAndGoesAway()
    {
        _context.NotificationCenter.ToastDuration = TimeSpan.FromMilliseconds(150);
        var window = await ShowAsync();
        var toast = window.GetVisualDescendants().OfType<Notice>().Single(notice => notice.Name == "ToastNotice");
        toast.IsVisible.Should().BeFalse();

        await _context.Notifications.PublishAsync(NotificationKind.Success, "Empresa cadastrada", "Padaria");
        Pump();

        toast.IsEffectivelyVisible.Should().BeTrue();
        toast.Kind.Should().Be(NoticeKind.Success);
        toast.Title.Should().Be("Empresa cadastrada");
        toast.Symbol.Should().Be(FASymbol.Accept);

        await Task.Delay(400, Xunit.TestContext.Current.CancellationToken);
        Pump();

        toast.IsVisible.Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task SavingACompany_ShowsToastAndFillsTheHistory()
    {
        var window = await ShowAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        var form = _context.Companies.Form!;
        form.CnpjText = "11.222.333/0001-81";
        form.LegalName = "Padaria";
        form.SelectedRegime = ContabilDesk.UI.ViewModels.RegimeOption.Find(TaxRegime.LucroReal);

        await _context.Companies.SaveCommand.ExecuteAsync(null);
        Pump();

        window.GetVisualDescendants().OfType<Notice>().Single(notice => notice.Name == "ToastNotice").Title.Should().Be("Empresa cadastrada");
        _context.NotificationCenter.UnreadCount.Should().Be(1);
    }

    [AvaloniaFact]
    public async Task Menu_GoesBackToTheOpenPageWhenLeavingTheFormIsDeclined()
    {
        var window = await ShowAsync();
        _context.Companies.NewCompanyCommand.Execute(null);
        _context.Companies.Form!.LegalName = "Rascunho";
        _context.Dialogs.ConfirmAnswer = false;
        Pump();
        var navigation = window.GetVisualDescendants().OfType<FANavigationView>().Single();
        var item = window.GetVisualDescendants().OfType<FANavigationViewItem>().First(menuItem => menuItem.Content as string == "Folha");

        var selected = new List<string?>();
        navigation.PropertyChanged += (_, args) =>
        {
            if (args.Property == FANavigationView.SelectedItemProperty)
            {
                selected.Add((navigation.SelectedItem as FANavigationViewItem)?.Content as string);
            }
        };

        Click(window, item);
        await Task.Delay(100, Xunit.TestContext.Current.CancellationToken);
        Pump();

        _context.Dialogs.Confirmations.Should().ContainSingle();
        _context.MainWindow.CurrentPage.Should().BeSameAs(_context.Companies);
        selected.Should().Equal("Folha", "Empresas");
        (navigation.SelectedItem as FANavigationViewItem)!.Content.Should().Be("Empresas");
    }
}
