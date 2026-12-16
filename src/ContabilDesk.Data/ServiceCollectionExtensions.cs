using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Obligations;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Settings;
using ContabilDesk.Data.Repositories;
using ContabilDesk.Data.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ContabilDesk.Data;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddData(this IServiceCollection services, string databasePath)
    {
        services.AddDbContextFactory<ContabilDeskContext>(options => options.UseSqlite($"Data Source={databasePath}"));
        services.AddSingleton<ICompanyRepository, CompanyRepository>();
        services.AddSingleton<ISettingStore, SettingStore>();
        services.AddSingleton<INotificationRepository, NotificationRepository>();
        services.AddSingleton<IPeriodRepository, PeriodRepository>();
        services.AddSingleton<IDocumentRepository, DocumentRepository>();
        services.AddSingleton<IInvoiceRepository, InvoiceRepository>();
        services.AddSingleton<IIssueRepository, IssueRepository>();
        services.AddSingleton<IStatementRepository, StatementRepository>();
        services.AddSingleton<IJournalRepository, JournalRepository>();
        services.AddSingleton<ILedgerRepository, LedgerRepository>();
        services.AddSingleton<IPayrollRepository, PayrollRepository>();
        services.AddSingleton<IProcessingRunRepository, ProcessingRunRepository>();
        services.AddSingleton<IObligationRepository, ObligationRepository>();
        services.AddSingleton<IObligationCatalogProvider>(new JsonObligationCatalogProvider(
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath))!, "tables"), Path.Combine(AppContext.BaseDirectory, "tables")));
        services.AddSingleton<IPayrollTablesProvider>(new JsonPayrollTablesProvider(
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath))!, "tables"), Path.Combine(AppContext.BaseDirectory, "tables")));
        services.AddSingleton<IAccountingFiles>(new JsonAccountingTablesProvider(
            [Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath))!, "tables"), Path.Combine(AppContext.BaseDirectory, "tables")]));
        services.AddSingleton<IDocumentStorage>(new FileDocumentStorage(DatabaseLocation.DocumentsFolder(databasePath)));
        return services;
    }
}
