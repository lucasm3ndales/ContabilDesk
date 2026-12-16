using ContabilDesk.Core.Review;
using ContabilDesk.Core.Obligations;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Issues;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Selection;
using ContabilDesk.UI.Services;
using ContabilDesk.UI.ViewModels;
using ContabilDesk.Tests.Shared;

namespace ContabilDesk.UI.Tests;

public sealed class TestContext
{
    public static readonly DateTimeOffset Now = new(2026, 12, 11, 10, 0, 0, TimeSpan.FromHours(-3));

    public TestContext()
    {
        CompanyService = new CompanyService(Repository);
        Selection = new WorkSelection(CompanyService, Settings, new FixedTimeProvider(Now));
        SelectionBar = new SelectionBarViewModel(Selection, CompanyService, new FixedTimeProvider(Now));
        Notifications = new NotificationService(NotificationRepository, new FixedTimeProvider(Now));
        NotificationCenter = new NotificationCenterViewModel(Notifications, Dialogs, new FixedTimeProvider(Now));
        Ledger = new LedgerService(LedgerRepository, AccountingFiles);
        Companies = new CompaniesViewModel(CompanyService, Lookup, Settings, Dialogs, Notifications, Ledger);
        PayrollTables = new PayrollTablesViewModel(PayrollTablesProvider, FilePicker, Dialogs, Notifications);
        Preferences = new SettingsViewModel(Ledger, Settings, new AppFolders("/dados", "/saidas"), FilePicker, Dialogs, Notifications, PayrollTables);
        var periods = new PeriodService(PeriodRepository);
        History = new HistoryService(RunRepository, PeriodRepository, Repository, DocumentRepository, new FixedTimeProvider(Now));
        InvoiceService = new InvoiceService(InvoiceRepository, IssueRepository, DocumentRepository, DocumentStorage, new FixedTimeProvider(Now));
        StatementService = new StatementService(StatementRepository, JournalRepository, IssueRepository, DocumentRepository, DocumentStorage, new FixedTimeProvider(Now));
        Reconciliation = new ReconciliationService(StatementService, StatementRepository, JournalRepository, IssueRepository, InvoiceService, AccountingTables, PeriodRepository, History, new FixedTimeProvider(Now));
        PayrollService = new PayrollService(PayrollRepository, PayrollTablesProvider, IssueRepository, DocumentRepository, DocumentStorage, History, new FixedTimeProvider(Now));
        DocumentService = new DocumentService(DocumentRepository, DocumentStorage, [InvoiceService, StatementService, PayrollService], History, new FixedTimeProvider(Now));
        Obligations = new ObligationService(ObligationCatalog, ObligationRepository, DocumentStorage, History, new FixedTimeProvider(Now));
        IssueService = new IssueService(IssueRepository, DocumentRepository);
        Reviews = new ReviewExportService(DocumentService, InvoiceService, Reconciliation, PayrollService, IssueService, Obligations, AccountingTables, Settings, History, new FixedTimeProvider(Now));
        Documents = new DocumentsViewModel(
            Selection,
            periods,
            DocumentService,
            FilePicker,
            Dialogs,
            Notifications,
            Reviews,
            Launcher,
            new AppFolders("/dados", OutputFolder));
        Invoices = new InvoicesViewModel(Selection, periods, InvoiceService, IssueService, Dialogs);
        Statement = new StatementViewModel(Selection, periods, Reconciliation, AccountingTables, Dialogs, Notifications);
        Journal = new JournalViewModel(Selection, periods, Reconciliation, AccountingTables, Dialogs, Notifications);
        Issues = new IssuesViewModel(Selection, periods, IssueService, Dialogs, Notifications);
        Payroll = new PayrollViewModel(Selection, periods, PayrollService, FilePicker, Dialogs, Notifications);
        ObligationsPage = new ObligationsViewModel(Selection, periods, Obligations, FilePicker, Launcher, Dialogs, Notifications, new FixedTimeProvider(Now));
        HistoryPage = new HistoryViewModel(History, DocumentService, Dialogs, Notifications);
        MainWindow = new MainWindowViewModel(Theme, Settings, Selection, SelectionBar, Companies, Documents, Invoices, Statement, Journal, Preferences, NotificationCenter, Issues, Payroll, ObligationsPage, HistoryPage);
    }

    public FakeCompanyRepository Repository { get; } = new();

    public string OutputFolder { get; } = Path.Combine(Path.GetTempPath(), $"contabildesk-output-{Guid.NewGuid():N}");

    public FakeProcessingRunRepository RunRepository { get; } = new();

    public HistoryService History { get; }

    public DocumentService DocumentService { get; }

    public FakeObligationCatalogProvider ObligationCatalog { get; } = new();

    public FakeObligationRepository ObligationRepository { get; } = new();

    public ObligationService Obligations { get; }

    public ReviewExportService Reviews { get; }

    public FakeFileLauncher Launcher { get; } = new();

    public ObligationsViewModel ObligationsPage { get; }

    public HistoryViewModel HistoryPage { get; }

    public FakeLedgerRepository LedgerRepository { get; } = new();

    public FakeAccountingFiles AccountingFiles { get; } = new();

    public LedgerService Ledger { get; }

    public SettingsViewModel Preferences { get; }

    public FakePeriodRepository PeriodRepository { get; } = new();

    public FakeDocumentRepository DocumentRepository { get; } = new();

    public FakeDocumentStorage DocumentStorage { get; } = new();

    public FakeFilePickerService FilePicker { get; } = new();

    public FakeInvoiceRepository InvoiceRepository { get; } = new();

    public FakeIssueRepository IssueRepository { get; } = new();

    public InvoiceService InvoiceService { get; }

    public FakeStatementRepository StatementRepository { get; } = new();

    public FakeJournalRepository JournalRepository { get; } = new();

    public FakeAccountingTablesProvider AccountingTables { get; } = new();

    public StatementService StatementService { get; }

    public ReconciliationService Reconciliation { get; }

    public DocumentsViewModel Documents { get; }

    public InvoicesViewModel Invoices { get; }

    public StatementViewModel Statement { get; }

    public JournalViewModel Journal { get; }

    public IssueService IssueService { get; }

    public IssuesViewModel Issues { get; }

    public FakeSettingStore Settings { get; } = new();

    public FakePayrollRepository PayrollRepository { get; } = new();

    public FakePayrollTablesProvider PayrollTablesProvider { get; } = new();

    public PayrollService PayrollService { get; }

    public PayrollViewModel Payroll { get; }

    public PayrollTablesViewModel PayrollTables { get; }

    public FakeCnpjLookup Lookup { get; } = new();

    public FakeThemeService Theme { get; } = new();

    public FakeDialogService Dialogs { get; } = new();

    public FakeNotificationRepository NotificationRepository { get; } = new();

    public NotificationService Notifications { get; }

    public NotificationCenterViewModel NotificationCenter { get; }

    public CompanyService CompanyService { get; }

    public WorkSelection Selection { get; }

    public SelectionBarViewModel SelectionBar { get; }

    public CompaniesViewModel Companies { get; }

    public MainWindowViewModel MainWindow { get; }

    public async Task<Company> AddCompanyAsync(string cnpj = "11222333000181", string name = "Padaria Pão Quente Ltda", TaxRegime regime = TaxRegime.SimplesNacional, bool isActive = true)
    {
        await CompanyService.SaveAsync(new Company { Cnpj = cnpj, LegalName = name, TaxRegime = regime, IsActive = isActive });
        return (await Repository.ListAsync()).First(company => company.Cnpj == cnpj);
    }
}
