using AwesomeAssertions;
using ContabilDesk.Data.Repositories;

namespace ContabilDesk.Data.Tests.Repositories;

public class SettingStoreTests : IAsyncLifetime
{
    private TestDatabase _database = null!;
    private SettingStore _store = null!;

    public async Task InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync();
        _store = new SettingStore(_database.ContextFactory);
    }

    public async Task DisposeAsync() => await _database.DisposeAsync();

    [Fact]
    public async Task Get_ReturnsNullWhenMissing()
    {
        (await _store.GetAsync("missing")).Should().BeNull();
    }

    [Fact]
    public async Task Set_StoresAndOverwritesValue()
    {
        await _store.SetAsync("theme", "dark");
        await _store.SetAsync("theme", "light");

        (await _store.GetAsync("theme")).Should().Be("light");
    }

    [Fact]
    public async Task Remove_DeletesOnlyTheGivenKey()
    {
        await _store.SetAsync("a", "1");
        await _store.SetAsync("b", "2");

        await _store.RemoveAsync("a");

        (await _store.GetAsync("a")).Should().BeNull();
        (await _store.GetAsync("b")).Should().Be("2");
    }

    [Fact]
    public async Task Remove_IgnoresMissingKey()
    {
        var action = () => _store.RemoveAsync("missing");

        await action.Should().NotThrowAsync();
    }
}
