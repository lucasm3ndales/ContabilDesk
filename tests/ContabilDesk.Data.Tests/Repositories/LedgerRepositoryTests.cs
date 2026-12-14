using AwesomeAssertions;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Entities;
using ContabilDesk.Data.Repositories;
using ContabilDesk.Data.Storage;
using Microsoft.EntityFrameworkCore;

namespace ContabilDesk.Data.Tests.Repositories;

public sealed class LedgerRepositoryTests : IAsyncLifetime
{
    private TestDatabase _database = null!;
    private LedgerRepository _repository = null!;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _repository = new LedgerRepository(_database.ContextFactory);
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    [Fact]
    public async Task Apply_StoresAccountsRulesAndPostingAccounts()
    {
        await _repository.ApplyAsync(new LedgerChanges(
            [new LedgerAccount { Code = "1.1", Name = "Banco" }],
            [new KeywordRule { Keyword = "TARIFA", Direction = RuleDirection.Debit, AccountCode = "1.1" }],
            new PostingAccounts("1.1", "2.2", "3.3")));

        (await _repository.ListAccountsAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(new { Code = "1.1", Name = "Banco", IsActive = true });
        (await _repository.ListRulesAsync()).Should().ContainSingle().Which.Direction.Should().Be(RuleDirection.Debit);
        (await _repository.GetPostingAccountsAsync()).Should().Be(new PostingAccounts("1.1", "2.2", "3.3"));

        await using var context = await _database.ContextFactory.CreateDbContextAsync();
        var direction = await context.Database.SqlQueryRaw<string>("SELECT Direction AS Value FROM KeywordRules").SingleAsync();
        direction.Should().Be("Debit");
    }

    [Fact]
    public async Task Apply_UpdatesStoredItemsAndPostingAccounts()
    {
        await _repository.ApplyAsync(new LedgerChanges([new LedgerAccount { Code = "1", Name = "Antigo" }], [], new PostingAccounts("1", "1", "1")));
        var account = (await _repository.ListAccountsAsync()).Single();
        account.Name = "Novo";
        account.IsActive = false;

        await _repository.ApplyAsync(new LedgerChanges([account], [], new PostingAccounts("9", "1", "1")));

        (await _repository.ListAccountsAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(new { Name = "Novo", IsActive = false });
        (await _repository.GetPostingAccountsAsync()).Bank.Should().Be("9");
    }

    [Fact]
    public async Task Apply_WithARepeatedCodeStoresNothing()
    {
        var action = () => _repository.ApplyAsync(new LedgerChanges(
            [new LedgerAccount { Code = "1", Name = "a" }, new LedgerAccount { Code = "1", Name = "b" }],
            [],
            new PostingAccounts("1", "1", "1")));

        await action.Should().ThrowAsync<DbUpdateException>();
        (await _repository.ListAccountsAsync()).Should().BeEmpty();
        (await _repository.GetPostingAccountsAsync()).Should().Be(PostingAccounts.Empty);
    }

    [Fact]
    public async Task ShippedTables_SeedARealDatabase()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ContabilDesk.sln")))
        {
            directory = directory.Parent;
        }

        var files = new JsonAccountingTablesProvider([Path.Combine(directory!.FullName, "tables")]);
        var service = new LedgerService(_repository, files);

        var tables = await service.LoadAsync();

        tables.Should().BeEquivalentTo(await files.LoadAsync(), options => options.WithStrictOrdering());
    }
}
