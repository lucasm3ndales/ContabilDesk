using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Selection;
using ContabilDesk.Core.Settings;
using ContabilDesk.UI.Services;

namespace ContabilDesk.UI.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly IThemeService _themeService;
    private readonly ISettingStore _settings;
    private readonly WorkSelection _selection;
    private readonly CompaniesViewModel _companies;
    private readonly DocumentsViewModel _documents;
    private readonly InvoicesViewModel _invoices;
    private readonly StatementViewModel _statement;
    private readonly JournalViewModel _journal;
    private readonly IssuesViewModel _issues;
    private readonly SettingsViewModel _preferences;
    private readonly PayrollViewModel _payroll;
    private readonly ObligationsViewModel _obligations;
    private readonly HistoryViewModel _history;

    public MainWindowViewModel(
        IThemeService themeService,
        ISettingStore settings,
        WorkSelection selection,
        SelectionBarViewModel selectionBar,
        CompaniesViewModel companies,
        DocumentsViewModel documents,
        InvoicesViewModel invoices,
        StatementViewModel statement,
        JournalViewModel journal,
        SettingsViewModel preferences,
        NotificationCenterViewModel notificationCenter,
        IssuesViewModel issues,
        PayrollViewModel payroll,
        ObligationsViewModel obligations,
        HistoryViewModel history)
    {
        _themeService = themeService;
        _settings = settings;
        _selection = selection;
        _companies = companies;
        _documents = documents;
        _invoices = invoices;
        _statement = statement;
        _journal = journal;
        _issues = issues;
        _preferences = preferences;
        _payroll = payroll;
        _obligations = obligations;
        _history = history;
        _companies.PeriodOpener = OpenPeriodAsync;
        _currentPage = companies;
        SelectionBar = selectionBar;
        SelectionBar.OpenCompaniesCommand = OpenCompaniesCommand;
        NotificationCenter = notificationCenter;
    }

    public SelectionBarViewModel SelectionBar { get; }

    public NotificationCenterViewModel NotificationCenter { get; }

    public bool ShowSelectionBar => CurrentPage.RequiresSelection;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowSelectionBar))]
    private PageViewModel _currentPage;

    public async Task StartAsync()
    {
        await NotificationCenter.InitializeAsync();
        await _selection.InitializeAsync();
        await SelectionBar.RefreshAsync();
        await CurrentPage.ActivateAsync();
    }

    [RelayCommand]
    private Task OpenCompanies() => NavigateAsync(PageKeys.Companies, "Empresas");

    private async Task OpenPeriodAsync(Company company)
    {
        await _selection.SelectCompanyAsync(company);
        await NavigateAsync(PageKeys.Period, "Competência");
    }

    public async Task NavigateAsync(string? key, string? title)
    {
        if (!await CurrentPage.ConfirmLeaveAsync())
        {
            return;
        }

        CurrentPage.Deactivate();

        CurrentPage = key switch
        {
            PageKeys.Companies => _companies,
            PageKeys.Period => _documents,
            PageKeys.Invoices => _invoices,
            PageKeys.Statement => _statement,
            PageKeys.Journal => _journal,
            PageKeys.Issues => _issues,
            PageKeys.Payroll => _payroll,
            PageKeys.Obligations => _obligations,
            PageKeys.History => _history,
            PageKeys.Settings => _preferences,
            PageKeys.Closing => new PlaceholderPageViewModel(title ?? string.Empty, requiresSelection: true),
            _ => new PlaceholderPageViewModel(title ?? string.Empty)
        };

        if (CurrentPage.RequiresSelection)
        {
            await SelectionBar.RefreshAsync();
        }

        await CurrentPage.ActivateAsync();
    }

    public string AppInfo { get; } = "Contabil Desk v" + typeof(MainWindowViewModel).Assembly.GetName().Version!.ToString(3);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SidebarToggleTip))]
    private bool _isPaneOpen = true;

    public string SidebarToggleTip => IsPaneOpen ? "Recolher menu" : "Expandir menu";

    public bool IsDarkTheme => _themeService.IsDark;

    public string ThemeToggleTip => IsDarkTheme ? "Alternar para tema claro" : "Alternar para tema escuro";

    [RelayCommand]
    private void ToggleSidebar() => IsPaneOpen = !IsPaneOpen;

    [RelayCommand]
    private void ToggleTheme()
    {
        _themeService.IsDark = !_themeService.IsDark;
        OnPropertyChanged(nameof(IsDarkTheme));
        OnPropertyChanged(nameof(ThemeToggleTip));
        _ = _settings.SetAsync(SettingKeys.Theme, _themeService.IsDark ? "dark" : "light");
    }
}
