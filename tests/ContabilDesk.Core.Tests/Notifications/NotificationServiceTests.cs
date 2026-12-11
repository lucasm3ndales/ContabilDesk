using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.Core.Tests.Notifications;

public class NotificationServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 30, 0, TimeSpan.FromHours(-3));

    private readonly FakeNotificationRepository _repository = new();
    private readonly NotificationService _service;

    public NotificationServiceTests()
    {
        _service = new NotificationService(_repository, new FixedTimeProvider(Now));
    }

    [Fact]
    public async Task Publish_StoresKindTextAndTheLocalClockTime()
    {
        await _service.PublishAsync(NotificationKind.Success, "Empresa salva", "Padaria");

        var stored = _repository.Stored.Should().ContainSingle().Subject;
        stored.Kind.Should().Be(NotificationKind.Success);
        stored.Title.Should().Be("Empresa salva");
        stored.Message.Should().Be("Padaria");
        stored.CreatedAt.Should().Be(new DateTime(2026, 12, 11, 10, 30, 0));
        stored.IsRead.Should().BeFalse();
    }

    [Fact]
    public async Task Publish_TrimsTextAndShortensWhatIsTooLong()
    {
        await _service.PublishAsync(NotificationKind.Info, "  " + new string('t', 300) + "  ", new string('m', 900));

        var stored = _repository.Stored.Single();
        stored.Title.Should().HaveLength(NotificationService.TitleMaxLength).And.EndWith("…");
        stored.Message.Should().HaveLength(NotificationService.MessageMaxLength).And.EndWith("…");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Publish_IgnoresEmptyTitle(string title)
    {
        await _service.PublishAsync(NotificationKind.Info, title, "mensagem");

        _repository.Stored.Should().BeEmpty();
    }

    [Fact]
    public async Task Publish_RaisesEventWithTheStoredItemAndHighlightFlag()
    {
        var received = new List<(Notification Notification, bool Highlight)>();
        _service.Published += (notification, highlight) => received.Add((notification, highlight));

        await _service.PublishAsync(NotificationKind.Warning, "Aviso", highlight: false);
        await _service.PublishAsync(NotificationKind.Error, "Erro");

        received.Select(item => (item.Notification.Title, item.Highlight)).Should().Equal(("Aviso", false), ("Erro", true));
        received[0].Notification.Id.Should().BePositive();
    }

    [Fact]
    public async Task Publish_NeverThrowsWhenTheRepositoryFails()
    {
        _repository.FailWith = new IOException("disco cheio");
        var raised = false;
        _service.Published += (_, _) => raised = true;

        var action = () => _service.PublishAsync(NotificationKind.Info, "Teste");

        await action.Should().NotThrowAsync();
        raised.Should().BeFalse();
    }

    [Fact]
    public async Task Publish_KeepsOnlyTheMostRecentOnesBeyondCapacity()
    {
        for (var index = 1; index <= NotificationService.Capacity + 5; index++)
        {
            await _service.PublishAsync(NotificationKind.Info, $"n{index}");
        }

        var list = await _service.ListAsync();

        list.Should().HaveCount(NotificationService.Capacity);
        list[0].Title.Should().Be($"n{NotificationService.Capacity + 5}");
        list[^1].Title.Should().Be("n6");
    }

    [Fact]
    public async Task List_ReturnsNewestFirst()
    {
        await _service.PublishAsync(NotificationKind.Info, "primeira");
        await _service.PublishAsync(NotificationKind.Info, "segunda");

        (await _service.ListAsync()).Select(item => item.Title).Should().Equal("segunda", "primeira");
    }

    [Fact]
    public async Task MarkRead_AffectsOnlyTheGivenItem()
    {
        await _service.PublishAsync(NotificationKind.Info, "a");
        await _service.PublishAsync(NotificationKind.Info, "b");
        var first = _repository.Stored[0].Id;

        await _service.MarkReadAsync(first);

        _repository.Stored.Select(item => item.IsRead).Should().Equal(true, false);
    }

    [Fact]
    public async Task MarkAllRead_And_Clear_Work()
    {
        await _service.PublishAsync(NotificationKind.Info, "a");
        await _service.PublishAsync(NotificationKind.Info, "b");

        await _service.MarkAllReadAsync();
        _repository.Stored.Should().OnlyContain(item => item.IsRead);

        await _service.ClearAsync();
        _repository.Stored.Should().BeEmpty();
    }
}
