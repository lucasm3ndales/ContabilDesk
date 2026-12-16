using System;
using System.Diagnostics;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using System.Threading.Tasks;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.History;
using ContabilDesk.Core.Obligations;
using ContabilDesk.Core.Review;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Issues;
using ContabilDesk.Core.Payroll;
using ContabilDesk.Core.Periods;
using ContabilDesk.Core.Notifications;
using ContabilDesk.Core.Selection;
using ContabilDesk.Core.Settings;
using ContabilDesk.Data;
using ContabilDesk.Sefaz;
using ContabilDesk.UI.Services;
using ContabilDesk.UI.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ContabilDesk.UI;

public static class Composition
{
    public static IServiceProvider Build(string databasePath)
    {
        var services = new ServiceCollection();

        services.AddData(databasePath);
        services.AddCnpjLookup();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ThemeService>();
        services.AddSingleton<IThemeService>(provider => provider.GetRequiredService<ThemeService>());
        services.AddSingleton<NotificationService>();
        services.AddSingleton<IDialogService>(provider => new DialogService(
            () => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow,
            provider.GetRequiredService<NotificationService>()));
        services.AddSingleton<CompanyService>();
        services.AddSingleton<LedgerService>();
        services.AddSingleton<IAccountingTablesProvider>(provider => provider.GetRequiredService<LedgerService>());
        services.AddSingleton(new AppFolders(
            Path.GetDirectoryName(Path.GetFullPath(databasePath))!,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ContabilDesk")));
        services.AddSingleton<WorkSelection>();
        services.AddSingleton<PeriodService>();
        services.AddSingleton<InvoiceService>();
        services.AddSingleton<StatementService>();
        services.AddSingleton<IssueService>();
        services.AddSingleton<PayrollService>();
        services.AddSingleton<HistoryService>();
        services.AddSingleton<ObligationService>();
        services.AddSingleton<ReviewExportService>();
        services.AddSingleton<IFileLauncher>(_ => new FileLauncher(
            () => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow));
        services.AddSingleton<ReconciliationService>();
        services.AddSingleton<IDocumentProcessor>(provider => provider.GetRequiredService<InvoiceService>());
        services.AddSingleton<IDocumentProcessor>(provider => provider.GetRequiredService<StatementService>());
        services.AddSingleton<IDocumentProcessor>(provider => provider.GetRequiredService<PayrollService>());
        services.AddSingleton<DocumentService>();
        services.AddSingleton<IFilePickerService>(_ => new FilePickerService(
            () => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow));
        services.AddSingleton<CompaniesViewModel>();
        services.AddSingleton<PayrollTablesViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<PayrollViewModel>();
        services.AddSingleton<ObligationsViewModel>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<DocumentsViewModel>();
        services.AddSingleton<InvoicesViewModel>();
        services.AddSingleton<StatementViewModel>();
        services.AddSingleton<JournalViewModel>();
        services.AddSingleton<IssuesViewModel>();
        services.AddSingleton<SelectionBarViewModel>();
        services.AddSingleton<NotificationCenterViewModel>();
        services.AddSingleton<MainWindowViewModel>();

        return services.BuildServiceProvider();
    }

    public static void Initialize(IServiceProvider provider, string databasePath)
    {
        var contextFactory = provider.GetRequiredService<IDbContextFactory<ContabilDeskContext>>();
        var settings = provider.GetRequiredService<ISettingStore>();

        var storedTheme = Task.Run(async () =>
        {
            await BackupAsync(provider, databasePath);
            await DatabaseInitializer.InitializeAsync(contextFactory, databasePath);
            return await settings.GetAsync(SettingKeys.Theme);
        }).GetAwaiter().GetResult();

        provider.GetRequiredService<ThemeService>().Initialize(storedTheme);
    }

    private static async Task BackupAsync(IServiceProvider provider, string databasePath)
    {
        try
        {
            await DatabaseBackup.CreateAsync(databasePath, provider.GetRequiredService<TimeProvider>());
        }
        catch (Exception exception)
        {
            Trace.TraceError(exception.ToString());
        }
    }
}
