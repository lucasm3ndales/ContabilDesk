using AwesomeAssertions;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Tests.Repositories;

public class NotificationRepositoryTests : IAsyncLifetime
{
    private TestDatabase _database = null!;
    private NotificationRepository _repository = null!;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _repository = new NotificationRepository(_database.ContextFactory);
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    private static Notification Create(string title, NotificationKind kind = NotificationKind.Info) => new()
    {
        Kind = kind,
        Title = title,
        Message = "mensagem",
        CreatedAt = new DateTime(2026, 12, 11, 10, 30, 0)
    };

    [Fact]
    public async Task Add_PersistsEveryFieldAndListReturnsNewestFirst()
    {
        await _repository.AddAsync(Create("primeira", NotificationKind.Success), 200);
        await _repository.AddAsync(Create("segunda", NotificationKind.Error), 200);

        var list = await _repository.ListAsync(10);

        list.Select(item => item.Title).Should().Equal("segunda", "primeira");
        list[0].Kind.Should().Be(NotificationKind.Error);
        list[1].Kind.Should().Be(NotificationKind.Success);
        list[0].Message.Should().Be("mensagem");
        list[0].CreatedAt.Should().Be(new DateTime(2026, 12, 11, 10, 30, 0));
        list[0].IsRead.Should().BeFalse();
        list[0].Id.Should().BePositive();
    }

    [Fact]
    public async Task Add_StoresKindAsReadableTextInTheColumn()
    {
        await _repository.AddAsync(Create("x", NotificationKind.Warning), 200);

        await using var context = await _database.ContextFactory.CreateDbContextAsync();
        var kinds = await context.Database.SqlQueryRaw<string>("SELECT Kind AS Value FROM Notifications").ToListAsync();

        kinds.Should().Equal("Warning");
    }

    [Fact]
    public async Task Add_DropsTheOldestOnesBeyondCapacity()
    {
        for (var index = 1; index <= 7; index++)
        {
            await _repository.AddAsync(Create($"n{index}"), 5);
        }

        var list = await _repository.ListAsync(100);

        list.Select(item => item.Title).Should().Equal("n7", "n6", "n5", "n4", "n3");
    }

    [Fact]
    public async Task List_RespectsTheLimit()
    {
        for (var index = 1; index <= 5; index++)
        {
            await _repository.AddAsync(Create($"n{index}"), 200);
        }

        (await _repository.ListAsync(2)).Select(item => item.Title).Should().Equal("n5", "n4");
    }

    [Fact]
    public async Task MarkRead_AffectsOnlyTheGivenItem()
    {
        await _repository.AddAsync(Create("a"), 200);
        await _repository.AddAsync(Create("b"), 200);
        var list = await _repository.ListAsync(10);

        await _repository.MarkReadAsync(list.Single(item => item.Title == "a").Id);

        (await _repository.ListAsync(10)).ToDictionary(item => item.Title, item => item.IsRead)
            .Should().BeEquivalentTo(new Dictionary<string, bool> { ["a"] = true, ["b"] = false });
    }

    [Fact]
    public async Task MarkAllRead_And_Clear_Work()
    {
        await _repository.AddAsync(Create("a"), 200);
        await _repository.AddAsync(Create("b"), 200);

        await _repository.MarkAllReadAsync();
        (await _repository.ListAsync(10)).Should().OnlyContain(item => item.IsRead);

        await _repository.ClearAsync();
        (await _repository.ListAsync(10)).Should().BeEmpty();
    }

    [Fact]
    public async Task ServiceOverRealDatabase_PublishesAndPersistsAcrossInstances()
    {
        var service = new NotificationService(_repository, TimeProvider.System);

        await service.PublishAsync(NotificationKind.Success, "Empresa salva", "Padaria");

        var again = new NotificationService(new NotificationRepository(_database.ContextFactory), TimeProvider.System);
        (await again.ListAsync()).Should().ContainSingle().Which.Title.Should().Be("Empresa salva");
    }
}
