using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Tests.Shared;
using ContabilDesk.UI.Controls;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.ViewModels;

public class NotificationCenterViewModelTests
{
    private readonly FakeNotificationRepository _repository = new();
    private readonly FakeDialogService _dialogs = new();
    private readonly NotificationService _service;
    private readonly NotificationCenterViewModel _center;
    private DateTimeOffset _now = TestContext.Now;

    public NotificationCenterViewModelTests()
    {
        var clock = new MutableTimeProvider(() => _now);
        _service = new NotificationService(_repository, clock);
        _center = new NotificationCenterViewModel(_service, _dialogs, clock) { ToastDuration = TimeSpan.FromMilliseconds(80) };
    }

    private sealed class MutableTimeProvider(Func<DateTimeOffset> now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now().ToUniversalTime();

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(-3), "test", "test");
    }

    private async Task PublishAsync(string title, NotificationKind kind = NotificationKind.Info, string message = "", bool highlight = true)
    {
        await _service.PublishAsync(kind, title, message, highlight);
        await Settled();
    }

    private static Task Settled() => Task.Delay(20, Xunit.TestContext.Current.CancellationToken);

    [Fact]
    public async Task Initialize_LoadsHistoryNewestFirstWithUnreadCount()
    {
        await _service.PublishAsync(NotificationKind.Info, "antiga");
        await _service.PublishAsync(NotificationKind.Success, "nova", "detalhe");
        await _repository.MarkReadAsync(_repository.Stored[0].Id);

        await _center.InitializeAsync();

        _center.Items.Select(item => item.Title).Should().Equal("nova", "antiga");
        _center.UnreadCount.Should().Be(1);
        _center.HasUnread.Should().BeTrue();
        _center.HasItems.Should().BeTrue();
        _center.IsEmpty.Should().BeFalse();
        _center.Items[0].Kind.Should().Be(NoticeKind.Success);
        _center.Items[0].HasMessage.Should().BeTrue();
        _center.Items[1].HasMessage.Should().BeFalse();
    }

    [Fact]
    public async Task Initialize_WithNothingStoredIsEmpty()
    {
        await _center.InitializeAsync();

        _center.IsEmpty.Should().BeTrue();
        _center.HasUnread.Should().BeFalse();
        _center.BellTip.Should().Be("Notificações");
    }

    [Fact]
    public async Task Initialize_SurvivesAStorageFailure()
    {
        _repository.FailWith = new IOException("indisponível");

        var action = () => _center.InitializeAsync();

        await action.Should().NotThrowAsync();
        _center.IsEmpty.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, "0", "Notificações")]
    [InlineData(1, "1", "Notificações (1 não lida)")]
    [InlineData(7, "7", "Notificações (7 não lidas)")]
    [InlineData(100, "99+", "Notificações (100 não lidas)")]
    public void Badge_TextsFollowTheUnreadCount(int unread, string text, string tip)
    {
        _center.UnreadCount = unread;

        _center.UnreadText.Should().Be(text);
        _center.BellTip.Should().Be(tip);
        _center.HasUnread.Should().Be(unread > 0);
    }

    [Theory]
    [InlineData(1, "1 não lida")]
    [InlineData(3, "3 não lidas")]
    public void Panel_SubtitleSummarizesUnread(int unread, string text)
    {
        _center.UnreadCount = unread;

        _center.UnreadSummary.Should().Be(text);
    }

    [Fact]
    public async Task Publish_UpdatesTheListAndBadgeLiveAndShowsAToast()
    {
        await _center.InitializeAsync();

        await PublishAsync("Empresa cadastrada", NotificationKind.Success, "Padaria");

        _center.Items.Should().ContainSingle();
        _center.UnreadCount.Should().Be(1);
        _center.HasToast.Should().BeTrue();
        _center.Toast!.Title.Should().Be("Empresa cadastrada");
        _center.Toast.Kind.Should().Be(NoticeKind.Success);
    }

    [Fact]
    public async Task Toast_DisappearsByItselfAfterTheDuration()
    {
        await PublishAsync("Aviso");

        await Task.Delay(250, Xunit.TestContext.Current.CancellationToken);

        _center.HasToast.Should().BeFalse();
        _center.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Toast_NewerOneReplacesTheOlderAndKeepsItsOwnTimer()
    {
        _center.ToastDuration = TimeSpan.FromMilliseconds(300);
        await PublishAsync("primeiro");
        await Task.Delay(200, Xunit.TestContext.Current.CancellationToken);
        await PublishAsync("segundo");

        await Task.Delay(180, Xunit.TestContext.Current.CancellationToken);

        _center.Toast.Should().NotBeNull();
        _center.Toast!.Title.Should().Be("segundo");
    }

    [Fact]
    public async Task Toast_CanBeDismissedByTheUser()
    {
        _center.ToastDuration = TimeSpan.FromSeconds(30);
        await PublishAsync("Aviso");

        _center.DismissToastCommand.Execute(null);

        _center.HasToast.Should().BeFalse();
    }

    [Fact]
    public async Task Publish_WithoutHighlightOnlyRecordsInTheHistory()
    {
        await PublishAsync("Registro", highlight: false);

        _center.HasToast.Should().BeFalse();
        _center.Items.Should().ContainSingle();
        _center.UnreadCount.Should().Be(1);
    }

    [Fact]
    public async Task Publish_WhilePanelIsOpenUpdatesTheListWithoutAToast()
    {
        await _center.ToggleCommand.ExecuteAsync(null);

        await PublishAsync("Aviso");

        _center.HasToast.Should().BeFalse();
        _center.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Toggle_OpensClosesAndHidesAnyToast()
    {
        await PublishAsync("Aviso");
        _center.HasToast.Should().BeTrue();

        await _center.ToggleCommand.ExecuteAsync(null);

        _center.IsOpen.Should().BeTrue();
        _center.HasToast.Should().BeFalse();

        await _center.ToggleCommand.ExecuteAsync(null);

        _center.IsOpen.Should().BeFalse();
    }

    [Fact]
    public async Task Close_ClosesThePanel()
    {
        await _center.ToggleCommand.ExecuteAsync(null);

        _center.CloseCommand.Execute(null);

        _center.IsOpen.Should().BeFalse();
    }

    [Fact]
    public async Task MarkRead_OnItemUpdatesBadgeAndKeepsOthersUnread()
    {
        await PublishAsync("a");
        await PublishAsync("b");

        await _center.Items.Single(item => item.Title == "a").MarkReadCommand.ExecuteAsync(null);

        _center.UnreadCount.Should().Be(1);
        _center.Items.Single(item => item.Title == "a").IsUnread.Should().BeFalse();
        _center.Items.Single(item => item.Title == "b").IsUnread.Should().BeTrue();
    }

    [Fact]
    public async Task MarkRead_OnAnAlreadyReadItemDoesNothing()
    {
        await PublishAsync("a");
        await _center.Items[0].MarkReadCommand.ExecuteAsync(null);
        _repository.FailWith = new IOException("não deve chamar");

        var action = () => _center.Items[0].MarkReadCommand.ExecuteAsync(null);

        await action.Should().NotThrowAsync();
        _dialogs.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task MarkAllRead_ClearsTheBadge()
    {
        await PublishAsync("a");
        await PublishAsync("b");

        await _center.MarkAllReadCommand.ExecuteAsync(null);

        _center.UnreadCount.Should().Be(0);
        _center.Items.Should().OnlyContain(item => !item.IsUnread);
    }

    [Fact]
    public async Task Clear_AsksFirstAndEmptiesTheHistoryWhenConfirmed()
    {
        await PublishAsync("a");
        _dialogs.ConfirmAnswer = true;

        await _center.ClearCommand.ExecuteAsync(null);

        _dialogs.Confirmations.Should().ContainSingle().Which.Title.Should().Be("Limpar as notificações?");
        _center.Items.Should().BeEmpty();
        _center.IsEmpty.Should().BeTrue();
        _repository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Clear_KeepsEverythingWhenUserDeclines()
    {
        await PublishAsync("a");
        _dialogs.ConfirmAnswer = false;

        await _center.ClearCommand.ExecuteAsync(null);

        _center.Items.Should().ContainSingle();
        _repository.Stored.Should().ContainSingle();
    }

    [Fact]
    public async Task Clear_WithNothingToClearDoesNotAsk()
    {
        await _center.ClearCommand.ExecuteAsync(null);

        _dialogs.Confirmations.Should().BeEmpty();
    }

    [Fact]
    public async Task Failures_OnActionsShowAModalInsteadOfThrowing()
    {
        await PublishAsync("a");
        _dialogs.ConfirmAnswer = true;
        _repository.FailWith = new IOException("bloqueado");

        await _center.MarkAllReadCommand.ExecuteAsync(null);
        await _center.ClearCommand.ExecuteAsync(null);
        await _center.Items[0].MarkReadCommand.ExecuteAsync(null);

        _dialogs.Errors.Should().HaveCount(3);
        _dialogs.Errors.Should().OnlyContain(error => error.Title == "Algo deu errado");
    }

    [Fact]
    public async Task Time_IsShownRelativeToTheOperatingSystemClock()
    {
        _now = new DateTimeOffset(2026, 12, 9, 8, 5, 0, TimeSpan.FromHours(-3));
        await _service.PublishAsync(NotificationKind.Info, "anteontem");
        _now = new DateTimeOffset(2026, 12, 10, 23, 59, 0, TimeSpan.FromHours(-3));
        await _service.PublishAsync(NotificationKind.Info, "ontem");
        _now = new DateTimeOffset(2026, 12, 11, 10, 30, 0, TimeSpan.FromHours(-3));
        await _service.PublishAsync(NotificationKind.Info, "hoje");

        await _center.InitializeAsync();

        _center.Items.Select(item => item.TimeText).Should().Equal("Hoje, 10:30", "Ontem, 23:59", "09/12/2026 08:05");
    }

    [Theory]
    [InlineData(NotificationKind.Info, NoticeKind.Info)]
    [InlineData(NotificationKind.Success, NoticeKind.Success)]
    [InlineData(NotificationKind.Warning, NoticeKind.Warning)]
    [InlineData(NotificationKind.Error, NoticeKind.Error)]
    public async Task Item_MapsEveryKindToTheMatchingNoticeKind(NotificationKind kind, NoticeKind expected)
    {
        await PublishAsync("x", kind);

        _center.Items.Single().Kind.Should().Be(expected);
    }
}
