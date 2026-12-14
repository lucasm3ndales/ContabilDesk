using System;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using System.Threading.Tasks;
using ContabilDesk.Core.Accounting;
using ContabilDesk.Core.Companies;
using ContabilDesk.Core.Documents;
using ContabilDesk.Core.Invoices;
using ContabilDesk.Core.Issues;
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
        services.AddSingleton<ReconciliationService>();
        services.AddSingleton<IDocumentProcessor>(provider => provider.GetRequiredService<InvoiceService>());
        services.AddSingleton<IDocumentProcessor>(provider => provider.GetRequiredService<StatementService>());
        services.AddSingleton<DocumentService>();
        services.AddSingleton<IFilePickerService>(_ => new FilePickerService(
            () => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow));
        services.AddSingleton<CompaniesViewModel>();
        services.AddSingleton<SettingsViewModel>();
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
            await DatabaseInitializer.InitializeAsync(contextFactory, databasePath);
            return await settings.GetAsync(SettingKeys.Theme);
        }).GetAwaiter().GetResult();

        provider.GetRequiredService<ThemeService>().Initialize(storedTheme);
    }
}
