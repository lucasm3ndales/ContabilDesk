using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Search;

namespace ContabilDesk.UI.ViewModels;

public sealed record DateColumn<TRow>(string Label, Func<TRow, DateTime> Value);

public sealed record ExtraFilter(Func<bool> IsActive, Action Clear);

public abstract partial class TableViewModel : ObservableObject
{
    public const int DefaultPageSize = 10;

    private const string InvalidDateMessage = "Data inválida. Use dia/mês/ano.";

    private readonly List<ExtraFilter> _extraFilters = [];
    private object? _context;
    private bool _isDateRejected;

    public event Action? Filtered;

    public abstract string? DateLabel { get; }

    public bool HasDateFilter => DateLabel is not null;

    public bool HasDates => StartDate is not null || EndDate is not null;

    public bool HasFilters => HasSearch || HasDates || _isDateRejected || _extraFilters.Any(filter => filter.IsActive());

    public abstract DateTime? SuggestedDate { get; }

    public string? DateError => _isDateRejected
        ? InvalidDateMessage
        : StartDate > EndDate ? "A data final é anterior à inicial." : null;

    public IReadOnlyList<int> PageSizeOptions { get; } = [DefaultPageSize, 25, 50, 100];

    public int PageNumber { get; private set; } = 1;

    public string? SortKey { get; private set; }

    public bool IsSortDescending { get; private set; }

    public bool HasSort => SortKey is not null;

    public abstract int TotalCount { get; }

    public int PageCount => Math.Max(1, (TotalCount + PageSize - 1) / PageSize);

    public bool HasItems => TotalCount > 0;

    public bool HasSearch => !string.IsNullOrWhiteSpace(SearchText);

    public string RangeText => HasItems
        ? $"{(PageNumber - 1) * PageSize + 1}–{Math.Min(PageNumber * PageSize, TotalCount)} de {TotalCount}"
        : string.Empty;

    public string PageText => $"Página {PageNumber} de {PageCount}";

    private bool CanGoBack => PageNumber > 1;

    private bool CanGoForward => PageNumber < PageCount;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private int _pageSize = DefaultPageSize;

    [ObservableProperty]
    private DateTime? _startDate;

    [ObservableProperty]
    private DateTime? _endDate;

    public abstract bool CanSort(string key);

    public void Add(ExtraFilter filter) => _extraFilters.Add(filter);

    public void NotifyFilters()
    {
        OnPropertyChanged(nameof(HasFilters));
        ClearFiltersCommand.NotifyCanExecuteChanged();
    }

    public void ResetPage() => PageNumber = 1;

    public void Follow(object context)
    {
        if (Equals(_context, context))
        {
            return;
        }

        _context = context;
        ResetPage();
        ClearDates();
    }

    public void RejectDate()
    {
        _isDateRejected = true;
        OnPropertyChanged(nameof(DateError));
        NotifyFilters();
    }

    public void AcceptDate()
    {
        _isDateRejected = false;
        OnPropertyChanged(nameof(DateError));
        NotifyFilters();
    }

    public void Sort(string key)
    {
        if (!CanSort(key))
        {
            return;
        }

        IsSortDescending = SortKey == key && !IsSortDescending;
        SortKey = key;
        PageNumber = 1;
        Rebuild();
        NotifySort();
    }

    protected abstract void Rebuild();

    protected abstract void ShowPage();

    protected void ClampPage() => PageNumber = Math.Clamp(PageNumber, 1, PageCount);

    protected void NotifyPage()
    {
        OnPropertyChanged(nameof(PageNumber));
        OnPropertyChanged(nameof(PageCount));
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(RangeText));
        OnPropertyChanged(nameof(PageText));
        OnPropertyChanged(nameof(SuggestedDate));
        GoFirstCommand.NotifyCanExecuteChanged();
        GoPreviousCommand.NotifyCanExecuteChanged();
        GoNextCommand.NotifyCanExecuteChanged();
        GoLastCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(HasFilters))]
    private void ClearFilters()
    {
        SearchText = string.Empty;
        ClearDates();

        foreach (var filter in _extraFilters.Where(filter => filter.IsActive()))
        {
            filter.Clear();
        }
    }

    private void ClearDates()
    {
        StartDate = null;
        EndDate = null;
        AcceptDate();
    }

    [RelayCommand(CanExecute = nameof(HasSort))]
    private void ClearSort()
    {
        SortKey = null;
        IsSortDescending = false;
        PageNumber = 1;
        Rebuild();
        NotifySort();
    }

    private void NotifySort()
    {
        OnPropertyChanged(nameof(HasSort));
        ClearSortCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void GoFirst() => GoTo(1);

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void GoPrevious() => GoTo(PageNumber - 1);

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private void GoNext() => GoTo(PageNumber + 1);

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private void GoLast() => GoTo(PageCount);

    private void GoTo(int page)
    {
        PageNumber = page;
        ShowPage();
    }

    private void Filter()
    {
        PageNumber = 1;
        Rebuild();
        NotifyFilters();
        Filtered?.Invoke();
    }

    private void FilterDates()
    {
        AcceptDate();
        OnPropertyChanged(nameof(HasDates));
        Filter();
    }

    partial void OnSearchTextChanged(string value) => Filter();

    partial void OnStartDateChanged(DateTime? value) => FilterDates();

    partial void OnEndDateChanged(DateTime? value) => FilterDates();

    partial void OnPageSizeChanged(int value)
    {
        PageNumber = 1;
        ShowPage();
    }
}

public sealed class TableViewModel<TRow>(
    IReadOnlyDictionary<string, Func<TRow, object>> sortValues,
    Func<TRow, IEnumerable<string>>? searchFields = null,
    DateColumn<TRow>? date = null) : TableViewModel
{
    private readonly IComparer<object> _order = new CellComparer(TextSearch.CreateOrder());
    private IReadOnlyList<TRow> _source = [];
    private IReadOnlyList<TRow> _items = [];

    public ObservableCollection<TRow> Rows { get; } = [];

    public IReadOnlyList<TRow> Source => _source;

    public IReadOnlyList<TRow> Items => _items;

    public override int TotalCount => _items.Count;

    public override string? DateLabel => date?.Label;

    public override DateTime? SuggestedDate => date is null || _source.Count == 0
        ? null
        : _source.Select(date.Value).Order().ElementAt(_source.Count / 2);

    public override bool CanSort(string key) => sortValues.ContainsKey(key);

    public void Load(IEnumerable<TRow> rows)
    {
        _source = rows.ToList();
        Rebuild();
    }

    protected override void Rebuild()
    {
        var found = searchFields is null || !HasSearch
            ? _source
            : _source.Where(row => TextSearch.Matches(SearchText, searchFields(row))).ToList();

        if (date is not null && HasDates)
        {
            found = found.Where(row => IsInside(date.Value(row))).ToList();
        }

        if (SortKey is { } key)
        {
            var value = sortValues[key];
            found = IsSortDescending ? found.OrderByDescending(value, _order).ToList() : found.OrderBy(value, _order).ToList();
        }

        _items = found;
        ShowPage();
    }

    private bool IsInside(DateTime value) =>
        (StartDate is not { } start || value.Date >= start.Date) && (EndDate is not { } end || value.Date <= end.Date);

    protected override void ShowPage()
    {
        ClampPage();
        Rows.Clear();

        foreach (var row in _items.Skip((PageNumber - 1) * PageSize).Take(PageSize))
        {
            Rows.Add(row);
        }

        NotifyPage();
    }

    private sealed class CellComparer(IComparer<string> text) : IComparer<object>
    {
        public int Compare(object? x, object? y) => x is string first && y is string second
            ? text.Compare(first, second)
            : Comparer<object>.Default.Compare(x, y);
    }
}
