using AwesomeAssertions;
using ContabilDesk.UI.ViewModels;

namespace ContabilDesk.UI.Tests.ViewModels;

public class TableViewModelTests
{
    private sealed record Item(string Name, int Size);

    private static TableViewModel<Item> Create(int count, bool isSearchable = true)
    {
        var table = new TableViewModel<Item>(
            new Dictionary<string, Func<Item, object>> { ["Name"] = item => item.Name, ["Size"] = item => item.Size },
            isSearchable ? item => [item.Name] : null);
        table.Load(Enumerable.Range(1, count).Select(number => new Item($"item {number}", count - number)));
        return table;
    }

    private static IEnumerable<string> Names(TableViewModel<Item> table) => table.Rows.Select(item => item.Name);

    [Fact]
    public void Load_ShowsTheFirstTenWithOneHundredAsLargestSize()
    {
        var table = Create(37);

        table.PageSizeOptions.Should().Equal(10, 25, 50, 100);
        table.Rows.Should().HaveCount(10);
        table.TotalCount.Should().Be(37);
        table.PageCount.Should().Be(4);
        table.RangeText.Should().Be("1–10 de 37");
        table.PageText.Should().Be("Página 1 de 4");
    }

    [Fact]
    public void Navigation_MovesBetweenPagesAndStopsAtTheEnds()
    {
        var table = Create(37);
        var atStart = (table.GoPreviousCommand.CanExecute(null), table.GoFirstCommand.CanExecute(null));

        table.GoNextCommand.Execute(null);
        var second = Names(table).First();
        table.GoLastCommand.Execute(null);
        var last = (table.RangeText, table.Rows.Count, table.GoNextCommand.CanExecute(null), table.GoLastCommand.CanExecute(null));
        table.GoPreviousCommand.Execute(null);
        var third = table.PageNumber;
        table.GoFirstCommand.Execute(null);

        atStart.Should().Be((false, false));
        second.Should().Be("item 11");
        last.Should().Be(("31–37 de 37", 7, false, false));
        third.Should().Be(3);
        table.PageNumber.Should().Be(1);
    }

    [Theory]
    [InlineData(25, 2)]
    [InlineData(50, 1)]
    [InlineData(100, 1)]
    public void PageSize_ShowsTheFirstPageAgain(int size, int pages)
    {
        var table = Create(37);
        table.GoLastCommand.Execute(null);

        table.PageSize = size;

        table.PageNumber.Should().Be(1);
        table.PageCount.Should().Be(pages);
        table.Rows.Should().HaveCount(Math.Min(size, 37));
    }

    [Fact]
    public void Sort_OrdersEveryItemBeforePagingAndTogglesTheDirection()
    {
        var table = Create(37);
        table.GoLastCommand.Execute(null);

        table.Sort("Size");
        var ascending = (Names(table).First(), table.PageNumber, table.IsSortDescending);
        table.Sort("Size");
        var descending = (Names(table).First(), table.IsSortDescending);
        table.Sort("Name");

        ascending.Should().Be(("item 37", 1, false));
        descending.Should().Be(("item 1", true));
        table.IsSortDescending.Should().BeFalse();
        Names(table).Take(3).Should().Equal("item 1", "item 2", "item 3");
    }

    [Fact]
    public void ClearSort_BringsBackTheLoadedOrderOnTheFirstPage()
    {
        var table = Create(37);
        var loaded = Names(table).ToList();
        var before = table.ClearSortCommand.CanExecute(null);
        table.Sort("Size");
        table.GoLastCommand.Execute(null);
        var sorted = (table.HasSort, table.ClearSortCommand.CanExecute(null));

        table.ClearSortCommand.Execute(null);

        before.Should().BeFalse();
        sorted.Should().Be((true, true));
        Names(table).Should().Equal(loaded);
        (table.SortKey, table.IsSortDescending, table.PageNumber, table.ClearSortCommand.CanExecute(null)).Should().Be((null, false, 1, false));
    }

    [Fact]
    public void ClearSort_KeepsTheFilters()
    {
        var table = Create(37);
        table.SearchText = "item 1";
        table.Sort("Size");

        table.ClearSortCommand.Execute(null);

        table.SearchText.Should().Be("item 1");
        table.TotalCount.Should().Be(13);
        Names(table).First().Should().Be("item 1");
    }

    [Fact]
    public void Sort_IgnoresAnUnknownColumn()
    {
        var table = Create(3);

        table.Sort("Other");

        table.SortKey.Should().BeNull();
        Names(table).Should().Equal("item 1", "item 2", "item 3");
    }

    [Fact]
    public void Search_FiltersEveryPageAndShowsTheFirstAgain()
    {
        var table = Create(37);
        var searched = 0;
        table.Filtered += () => searched++;
        table.GoLastCommand.Execute(null);

        table.SearchText = "item 3";

        table.PageNumber.Should().Be(1);
        table.TotalCount.Should().Be(11);
        Names(table).Should().StartWith(["item 3", "item 13", "item 23", "item 30"]);
        table.Source.Should().HaveCount(37);
        searched.Should().Be(1);
    }

    [Fact]
    public void Search_WithoutFieldsOnlyWarnsTheOwner()
    {
        var table = Create(12, isSearchable: false);
        var searched = 0;
        table.Filtered += () => searched++;

        table.SearchText = "nada";

        table.TotalCount.Should().Be(12);
        searched.Should().Be(1);
    }

    [Fact]
    public void Load_KeepsThePageAndClampsItWhenItemsDisappear()
    {
        var table = Create(37);
        table.GoLastCommand.Execute(null);

        table.Load(Enumerable.Range(1, 35).Select(number => new Item($"item {number}", number)));
        var kept = table.PageNumber;
        table.Load(Enumerable.Range(1, 12).Select(number => new Item($"item {number}", number)));
        var clamped = table.PageNumber;
        table.Load([]);

        kept.Should().Be(4);
        clamped.Should().Be(2);
        table.PageNumber.Should().Be(1);
        table.RangeText.Should().BeEmpty();
        table.HasItems.Should().BeFalse();
    }

    private static TableViewModel<DateTime> CreateDated()
    {
        var table = new TableViewModel<DateTime>(
            new Dictionary<string, Func<DateTime, object>> { ["Date"] = date => date },
            date: new DateColumn<DateTime>("Data", date => date));
        table.Load(Enumerable.Range(1, 30).Select(day => new DateTime(2026, 11, day, 18, 30, 0)));
        return table;
    }

    [Theory]
    [InlineData(5, 7, 3)]
    [InlineData(29, null, 2)]
    [InlineData(null, 4, 4)]
    [InlineData(6, 6, 1)]
    [InlineData(7, 5, 0)]
    public void Dates_KeepTheDaysInsideThePeriodIncludingBothEnds(int? start, int? end, int expected)
    {
        var table = CreateDated();
        table.GoLastCommand.Execute(null);
        var filtered = 0;
        table.Filtered += () => filtered++;

        table.StartDate = start is { } first ? new DateTime(2026, 11, first) : null;
        table.EndDate = end is { } last ? new DateTime(2026, 11, last) : null;

        table.TotalCount.Should().Be(expected);
        table.PageNumber.Should().Be(1);
        table.HasDates.Should().BeTrue();
        (table.DateError is null).Should().Be(expected > 0);
        filtered.Should().BeGreaterThan(0);
    }

    [Fact]
    public void ClearFilters_ShowsEverythingAgain()
    {
        var table = CreateDated();
        table.StartDate = new DateTime(2026, 11, 29);
        table.RejectDate();

        table.ClearFiltersCommand.Execute(null);

        table.TotalCount.Should().Be(30);
        table.HasDates.Should().BeFalse();
        table.DateError.Should().BeNull();
    }

    [Fact]
    public void Follow_ForgetsThePeriodAndThePageOnlyWhenTheContextChanges()
    {
        var table = CreateDated();
        table.Follow((1, 11));
        table.StartDate = new DateTime(2026, 11, 2);
        table.GoNextCommand.Execute(null);

        table.Follow((1, 11));
        var same = (table.StartDate?.Day, table.PageNumber);
        table.Follow((2, 11));

        same.Should().Be((2, 2));
        table.StartDate.Should().BeNull();
        table.PageNumber.Should().Be(1);
    }

    [Fact]
    public void Table_WithoutDateColumnHasNoDateFilter()
    {
        var table = Create(3);

        table.HasDateFilter.Should().BeFalse();
        table.SuggestedDate.Should().BeNull();
    }

    [Fact]
    public void ClearFilters_ClearsOnlyTheActiveScreenFiltersAndKeepsPageSize()
    {
        var table = Create(40);
        var isActive = false;
        var cleared = 0;
        table.Add(new ExtraFilter(() => isActive, () =>
        {
            isActive = false;
            cleared++;
        }));
        table.PageSize = 25;
        var idle = table.ClearFiltersCommand.CanExecute(null);

        isActive = true;
        table.NotifyFilters();
        var withOption = table.ClearFiltersCommand.CanExecute(null);
        table.ClearFiltersCommand.Execute(null);
        table.ClearFiltersCommand.Execute(null);

        idle.Should().BeFalse();
        withOption.Should().BeTrue();
        cleared.Should().Be(1);
        table.HasFilters.Should().BeFalse();
        table.PageSize.Should().Be(25);
    }
}
