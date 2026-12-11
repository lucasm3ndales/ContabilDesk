using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Periods;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.Services;
using FluentAvalonia.UI.Controls;

namespace ContabilDesk.UI.Tests.Views;

public class DialogServiceTests
{
    private readonly FakeNotificationRepository _notificationRepository = new();
    private readonly NotificationService _notifications;

    public DialogServiceTests()
    {
        _notifications = new NotificationService(_notificationRepository, new FixedTimeProvider(TestContext.Now));
    }

    private (Window Window, DialogService Service) Create()
    {
        var window = new Window { Width = 800, Height = 600, Content = new TextBlock { Text = "fundo" } };
        window.Show();
        return (window, new DialogService(() => window, _notifications));
    }

    private static void Pump()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static IEnumerable<string?> Texts(Window window) => window.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text);

    [AvaloniaFact]
    public async Task Confirm_ShowsTitleMessageAndBothButtonsAsAModalOverTheWindow()
    {
        var (window, service) = Create();

        var answer = service.ConfirmAsync("Descartar?", "Perde tudo.", "Descartar", "Continuar editando");
        Pump();

        answer.IsCompleted.Should().BeFalse();
        var dialog = window.GetVisualDescendants().OfType<FAContentDialog>().Single();
        dialog.Title.Should().Be("Descartar?");
        dialog.PrimaryButtonText.Should().Be("Descartar");
        dialog.CloseButtonText.Should().Be("Continuar editando");
        dialog.DefaultButton.Should().Be(FAContentDialogButton.Close);
        Texts(window).Should().Contain("Perde tudo.");

        dialog.Hide(FAContentDialogResult.Primary);
        (await answer).Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task PickPeriod_StartsAtTheGivenMonthAndReturnsTheChosenOne()
    {
        var (window, service) = Create();

        var answer = service.PickPeriodAsync("Mover", "Escolha a competência.", new YearMonth(2026, 10), "Mover", "Cancelar");
        Pump();

        var dialog = window.GetVisualDescendants().OfType<FAContentDialog>().Single();
        dialog.Title.Should().Be("Mover");
        dialog.PrimaryButtonText.Should().Be("Mover");
        dialog.CloseButtonText.Should().Be("Cancelar");
        dialog.DefaultButton.Should().Be(FAContentDialogButton.Primary);
        Texts(window).Should().Contain("Escolha a competência.");
        var boxes = window.GetVisualDescendants().OfType<ComboBox>().ToList();
        boxes.Should().HaveCount(2);
        Convert.ToString(boxes[0].SelectedItem).Should().Be("Outubro");
        boxes[1].SelectedItem.Should().Be(2026);
        ((IEnumerable<int>)boxes[1].ItemsSource!).Should().Contain([2021, 2026, 2028]);

        boxes[0].SelectedIndex = 2;
        boxes[1].SelectedItem = 2025;
        dialog.Hide(FAContentDialogResult.Primary);

        (await answer).Should().Be(new YearMonth(2025, 3));
    }

    [AvaloniaFact]
    public async Task PickPeriod_CancelReturnsNothing()
    {
        var (window, service) = Create();

        var answer = service.PickPeriodAsync("Mover", "Escolha.", new YearMonth(2026, 10), "Mover", "Cancelar");
        Pump();
        window.GetVisualDescendants().OfType<FAContentDialog>().Single().Hide(FAContentDialogResult.None);

        (await answer).Should().BeNull();
    }

    [AvaloniaFact]
    public async Task Confirm_ReturnsFalseWhenUserChoosesTheCloseButton()
    {
        var (window, service) = Create();

        var answer = service.ConfirmAsync("Descartar?", "Perde tudo.", "Descartar", "Continuar editando");
        Pump();
        window.GetVisualDescendants().OfType<FAContentDialog>().Single().Hide(FAContentDialogResult.None);

        (await answer).Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Confirm_EscapeCancels()
    {
        var (window, service) = Create();

        var answer = service.ConfirmAsync("Descartar?", "Perde tudo.", "Descartar", "Continuar editando");
        Pump();
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Pump();

        (await answer.WaitAsync(TimeSpan.FromSeconds(3))).Should().BeFalse();
    }

    [AvaloniaFact]
    public async Task Error_ShowsOnlyACloseButtonAndWaitsForTheUser()
    {
        var (window, service) = Create();

        var shown = service.ShowErrorAsync("Algo deu errado", "Falhou.");
        Pump();

        shown.IsCompleted.Should().BeFalse();
        var dialog = window.GetVisualDescendants().OfType<FAContentDialog>().Single();
        dialog.CloseButtonText.Should().Be("Fechar");
        dialog.PrimaryButtonText.Should().BeNullOrEmpty();
        dialog.Hide();
        await shown;
    }

    [AvaloniaFact]
    public async Task TwoDialogsAtOnceAreShownOneAfterTheOther()
    {
        var (window, service) = Create();

        var first = service.ShowErrorAsync("Primeiro", "A");
        var second = service.ShowErrorAsync("Segundo", "B");
        Pump();

        window.GetVisualDescendants().OfType<FAContentDialog>().Single().Title.Should().Be("Primeiro");

        window.GetVisualDescendants().OfType<FAContentDialog>().Single().Hide();
        await first;
        Pump();

        window.GetVisualDescendants().OfType<FAContentDialog>().Single().Title.Should().Be("Segundo");
        window.GetVisualDescendants().OfType<FAContentDialog>().Single().Hide();
        await second;
    }

    [AvaloniaFact]
    public async Task Error_IsRecordedInTheHistoryWithoutAToast()
    {
        var (window, service) = Create();
        var highlights = new List<bool>();
        _notifications.Published += (_, highlight) => highlights.Add(highlight);

        var shown = service.ShowErrorAsync("Algo deu errado", "Falhou.");
        Pump();
        window.GetVisualDescendants().OfType<FAContentDialog>().Single().Hide();
        await shown;

        var stored = _notificationRepository.Stored.Should().ContainSingle().Subject;
        stored.Kind.Should().Be(NotificationKind.Error);
        stored.Title.Should().Be("Algo deu errado");
        stored.Message.Should().Be("Falhou.");
        highlights.Should().Equal(false);
    }

    [AvaloniaFact]
    public async Task Confirm_IsNotRecordedInTheHistory()
    {
        var (window, service) = Create();

        var answer = service.ConfirmAsync("Descartar?", "Perde tudo.", "Descartar", "Continuar editando");
        Pump();
        window.GetVisualDescendants().OfType<FAContentDialog>().Single().Hide(FAContentDialogResult.Primary);
        await answer;

        _notificationRepository.Stored.Should().BeEmpty();
    }
}
