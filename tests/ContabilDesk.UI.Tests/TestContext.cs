using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Entities;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Issues;
using ContabilDesk.Core.Notifications;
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
        Preferences = new SettingsViewModel(Ledger, Settings, new AppFolders("/dados", "/saidas"), FilePicker, Dialogs, Notifications);
        var periods = new PeriodService(PeriodRepository);
        InvoiceService = new InvoiceService(InvoiceRepository, IssueRepository, DocumentRepository, DocumentStorage, new FixedTimeProvider(Now));
        StatementService = new StatementService(StatementRepository, JournalRepository, IssueRepository, DocumentRepository, DocumentStorage, new FixedTimeProvider(Now));
        Reconciliation = new ReconciliationService(StatementService, StatementRepository, JournalRepository, IssueRepository, InvoiceService, AccountingTables, new FixedTimeProvider(Now));
        Documents = new DocumentsViewModel(
            Selection,
            periods,
            new DocumentService(DocumentRepository, DocumentStorage, [InvoiceService, StatementService], new FixedTimeProvider(Now)),
            FilePicker,
            Dialogs,
            Notifications);
        IssueService = new IssueService(IssueRepository, DocumentRepository);
        Invoices = new InvoicesViewModel(Selection, periods, InvoiceService, IssueService, Dialogs);
        Statement = new StatementViewModel(Selection, periods, Reconciliation, AccountingTables, Dialogs, Notifications);
        Journal = new JournalViewModel(Selection, periods, Reconciliation, AccountingTables, Dialogs, Notifications);
        Issues = new IssuesViewModel(Selection, periods, IssueService, Dialogs, Notifications);
        MainWindow = new MainWindowViewModel(Theme, Settings, Selection, SelectionBar, Companies, Documents, Invoices, Statement, Journal, Preferences, NotificationCenter, Issues);
    }

    public FakeCompanyRepository Repository { get; } = new();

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
